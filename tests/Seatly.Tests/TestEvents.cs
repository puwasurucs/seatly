using Npgsql;

using Seatly.Seating;

namespace Seatly.Tests;

/// <summary>
/// Creates events through Seating, as publishing does. Publishing itself refuses an event that has already started,
/// and the hold tests need those too.
/// </summary>
internal static class TestEvents
{
    /// <summary>The times are relative to the database's clock, and the event is on sale by default.</summary>
    public static async Task<Guid> CreateEventAsync(
        this SeatlyApp app, int rows = 1, int seatsPerRow = 4, TimeSpan? opensIn = null, TimeSpan? startsIn = null)
    {
        await using NpgsqlConnection connection = new(app.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlTransaction transaction =
            await connection.BeginTransactionAsync(TestContext.Current.CancellationToken);

        Guid id = await transaction.CreateEventAsync(rows, seatsPerRow, opensIn, startsIn);
        await transaction.CommitAsync(TestContext.Current.CancellationToken);

        return id;
    }

    /// <inheritdoc cref="CreateEventAsync(SeatlyApp, int, int, TimeSpan?, TimeSpan?)"/>
    public static async Task<Guid> CreateEventAsync(
        this NpgsqlTransaction transaction,
        int rows = 1,
        int seatsPerRow = 4,
        TimeSpan? opensIn = null,
        TimeSpan? startsIn = null)
    {
        await using NpgsqlCommand command = new("SELECT now()", transaction.Connection, transaction);
        DateTimeOffset now = (DateTime)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;

        EventDetails details = new(
            Guid.CreateVersion7(),
            "Test event",
            Country.Sweden,
            250,
            now + (opensIn ?? TimeSpan.FromHours(-1)),
            now + (startsIn ?? TimeSpan.FromHours(1)));
        await EventSeats.AddAsync(
            transaction, details, rows, seatsPerRow, TestContext.Current.CancellationToken);

        return details.Id;
    }
}