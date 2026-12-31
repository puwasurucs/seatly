using Npgsql;

namespace Seatly.Tests;

internal static class Database
{
    /// <summary>Runs SQL on its own connection, so that it sees only what is committed.</summary>
    public static async Task<object?> RunSqlAsync(this SeatlyApp app, string sql, params object[] values)
    {
        await using NpgsqlConnection connection = new(app.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlCommand command = new(sql, connection);
        foreach (object value in values)
        {
            command.Parameters.Add(new() { Value = value });
        }

        return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
    }

    /// <returns>How many events, copies and seats there are.</returns>
    public static async Task<(long Events, long Copies, long Seats)> CountAsync(this SeatlyApp app, Guid eventId)
    {
        return (
            (long)(await app.RunSqlAsync("SELECT count(*) FROM events.events WHERE id = $1", eventId))!,
            (long)(await app.RunSqlAsync("SELECT count(*) FROM seating.events WHERE id = $1", eventId))!,
            (long)(await app.RunSqlAsync("SELECT count(*) FROM seating.seats WHERE event_id = $1", eventId))!);
    }
}