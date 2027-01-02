using Npgsql;

using Seatly.Seating.Data;

namespace Seatly.Seating;

public static class EventSeats
{
    /// <summary>
    /// Saves Seating's copy of a published event and all of its seats, in the caller's transaction (ADR 8).
    /// </summary>
    public static async Task AddAsync(
        NpgsqlTransaction transaction,
        EventDetails details,
        int rows,
        int seatsPerRow,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlBatch batch = new(transaction.Connection, transaction)
        {
            BatchCommands =
            {
                new NpgsqlBatchCommand(SeatSql.AddEvent)
                {
                    Parameters =
                    {
                        new() { Value = details.Id },
                        new() { Value = details.Name },
                        new() { Value = details.Price },
                        new() { Value = details.OnSaleAt },
                        new() { Value = details.StartsAt },
                        new() { Value = details.Country.ToString() },
                    },
                },
                new NpgsqlBatchCommand(SeatSql.AddSeats)
                {
                    Parameters =
                    {
                        new() { Value = details.Id },
                        new() { Value = rows },
                        new() { Value = seatsPerRow },
                    },
                },
            },
        };

        await batch.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Changes Seating's copy of a published event, in the caller's transaction (ADR 13).</summary>
    public static async Task ChangeEventAsync(
        NpgsqlTransaction transaction,
        Guid eventId,
        string name,
        DateTimeOffset startsAt,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlCommand command = new(SeatSql.ChangeEvent, transaction.Connection, transaction)
        {
            Parameters =
            {
                new() { Value = eventId },
                new() { Value = name },
                new() { Value = startsAt },
            },
        };

        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
        {
            throw new InvalidOperationException($"Seating has no copy of event {eventId}.");
        }
    }
}