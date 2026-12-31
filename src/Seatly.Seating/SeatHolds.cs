using System.Data;
using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Options;

using Npgsql;

using Seatly.Seating.Data;

namespace Seatly.Seating;

public sealed class SeatHolds(NpgsqlConnection connection, IOptions<HoldOptions> options)
{
    private const int MaxSeats = 4;

    /// <summary>Holds all of the seats or none of them (F6).</summary>
    public async Task<HoldResult> HoldAsync(
        Guid eventId, IReadOnlyCollection<Seat> seats, CancellationToken cancellationToken = default)
    {
        if (seats.Count is < 1 or > MaxSeats)
        {
            return new HoldResult.InvalidSelection($"Choose 1 to {MaxSeats} seats.");
        }

        if (seats.Any(seat => seat.Row < 1 || seat.Number < 1))
        {
            return new HoldResult.InvalidSelection("Row and seat numbers start at 1.");
        }

        if (seats.Distinct().Count() != seats.Count)
        {
            return new HoldResult.InvalidSelection("Choose each seat only once.");
        }

        if (connection.State == ConnectionState.Closed)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);
        HoldResult result = await TryHoldAsync(transaction, eventId, seats, cancellationToken);

        if (result is HoldResult.Held)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        else
        {
            await transaction.RollbackAsync(cancellationToken);
        }

        return result;
    }

    /// <summary>
    /// Claims the seats in the caller's transaction. Unless the result is <see cref="HoldResult.Held"/>,
    /// the caller must roll back, because some of the seats may have been claimed.
    /// </summary>
    internal async Task<HoldResult> TryHoldAsync(
        NpgsqlTransaction transaction,
        Guid eventId,
        IReadOnlyCollection<Seat> seats,
        CancellationToken cancellationToken)
    {
        Guid holdId = Guid.CreateVersion7();
        string secret = RandomNumberGenerator.GetHexString(64, lowercase: true);

        // Overlapping holds would deadlock if they locked the same seats in different orders (ADR 1).
        Seat[] orderedSeats = [.. seats.OrderBy(seat => seat.Row).ThenBy(seat => seat.Number)];

        await using NpgsqlBatch batch = new(connection, transaction);
        batch.BatchCommands.Add(new NpgsqlBatchCommand(SeatSql.CreateHold)
        {
            Parameters =
            {
                new() { Value = holdId },
                new() { Value = eventId },
                new() { Value = SHA256.HashData(Encoding.ASCII.GetBytes(secret)) },
                new() { Value = options.Value.Duration },
            },
        });

        foreach (Seat seat in orderedSeats)
        {
            batch.BatchCommands.Add(new NpgsqlBatchCommand(SeatSql.ClaimSeat)
            {
                Parameters =
                {
                    new() { Value = holdId },
                    new() { Value = eventId },
                    new() { Value = seat.Row },
                    new() { Value = seat.Number },
                },
            });
        }

        DateTimeOffset? expiresAt = null;
        await using (NpgsqlDataReader reader = await batch.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                expiresAt = await reader.GetFieldValueAsync<DateTimeOffset>(0, cancellationToken);
            }
        }

        if (expiresAt is null)
        {
            return await ExplainClosedSaleAsync(transaction, eventId, cancellationToken);
        }

        Seat[] taken = [.. orderedSeats.Where((_, index) => batch.BatchCommands[index + 1].RecordsAffected == 0)];

        return taken.Length == 0
            ? new HoldResult.Held(holdId, secret, expiresAt.Value)
            : new HoldResult.SeatsTaken(taken);
    }

    // Must run in the transaction of the refused hold, where now() still returns the same time.
    private async Task<HoldResult> ExplainClosedSaleAsync(
        NpgsqlTransaction transaction, Guid eventId, CancellationToken cancellationToken)
    {
        await using NpgsqlCommand command = new(SeatSql.GetSaleOpening, connection, transaction)
        {
            Parameters = { new() { Value = eventId } },
        };
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            return new HoldResult.EventNotFound();
        }

        return reader.GetBoolean(1)
            ? new HoldResult.NotOnSaleYet(reader.GetFieldValue<DateTimeOffset>(0))
            : new HoldResult.SaleEnded();
    }
}