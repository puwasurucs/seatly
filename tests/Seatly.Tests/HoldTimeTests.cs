using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using NpgsqlTypes;

using Seatly.Seating;

namespace Seatly.Tests;

/// <summary>
/// The exact moments when holds expire and sales open and end. In PostgreSQL now() does not move during a transaction,
/// so each test uses a time relative to now() and tries a hold in the same transaction, without waiting.
/// </summary>
[Collection(SeatlyAppCollection.Name)]
public class HoldTimeTests(SeatlyApp app)
{
    private static readonly TimeSpan Smallest = TimeSpan.FromMicroseconds(1);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public Task AHeldSeatIsFreeFromExactlyItsExpiryTime()
    {
        return InTransactionAsync(async (transaction, holdAsync) =>
        {
            Guid eventId = await transaction.CreateEventAsync();
            Assert.IsType<HoldResult.Held>(await holdAsync(eventId));

            await SetExpiryAsync(transaction, eventId, Smallest);
            Assert.IsType<HoldResult.SeatsTaken>(await holdAsync(eventId));

            await SetExpiryAsync(transaction, eventId, TimeSpan.Zero);
            Assert.IsType<HoldResult.Held>(await holdAsync(eventId));
        });
    }

    [Fact]
    public Task TheSaleIsOpenFromExactlyItsOpeningTime()
    {
        return InTransactionAsync(async (transaction, holdAsync) =>
        {
            Guid opensNext = await transaction.CreateEventAsync(opensIn: Smallest);
            Assert.IsType<HoldResult.NotOnSaleYet>(await holdAsync(opensNext));

            Guid opensNow = await transaction.CreateEventAsync(opensIn: TimeSpan.Zero);
            Assert.IsType<HoldResult.Held>(await holdAsync(opensNow));
        });
    }

    [Fact]
    public Task TheSaleEndsAtExactlyTheStartOfTheEvent()
    {
        return InTransactionAsync(async (transaction, holdAsync) =>
        {
            Guid startsNow = await transaction.CreateEventAsync(startsIn: TimeSpan.Zero);
            Assert.IsType<HoldResult.SaleEnded>(await holdAsync(startsNow));

            Guid startsNext = await transaction.CreateEventAsync(startsIn: Smallest);
            Assert.IsType<HoldResult.Held>(await holdAsync(startsNext));
        });
    }

    [Fact]
    public Task ASeatWithAnOwnerButNoExpiryTimeIsNeverFree()
    {
        return InTransactionAsync(async (transaction, holdAsync) =>
        {
            Guid eventId = await transaction.CreateEventAsync();
            Assert.IsType<HoldResult.Held>(await holdAsync(eventId));

            await SetExpiryAsync(transaction, eventId, null);
            Assert.IsType<HoldResult.SeatsTaken>(await holdAsync(eventId));
        });
    }

    private static async Task SetExpiryAsync(NpgsqlTransaction transaction, Guid eventId, TimeSpan? fromNow)
    {
        await using NpgsqlCommand command = new(
            """
            UPDATE seating.seats SET hold_expires_at = now() + $2
            WHERE event_id = $1 AND hold_id IS NOT NULL
            """,
            transaction.Connection,
            transaction);
        command.Parameters.Add(new() { Value = eventId });
        command.Parameters.Add(new() { Value = fromNow ?? (object)DBNull.Value, NpgsqlDbType = NpgsqlDbType.Interval });
        Assert.Equal(1, await command.ExecuteNonQueryAsync(Cancellation));
    }

    private async Task InTransactionAsync(Func<NpgsqlTransaction, Func<Guid, Task<HoldResult>>, Task> test)
    {
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        SeatHolds seatHolds = scope.ServiceProvider.GetRequiredService<SeatHolds>();
        NpgsqlConnection connection = scope.ServiceProvider.GetRequiredService<NpgsqlConnection>();
        await connection.OpenAsync(Cancellation);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(Cancellation);

        await test(transaction, eventId => seatHolds.TryHoldAsync(transaction, eventId, [new Seat(1, 1)], Cancellation));
    }
}