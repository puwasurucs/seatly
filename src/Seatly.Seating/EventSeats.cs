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
}