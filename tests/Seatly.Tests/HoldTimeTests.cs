using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Seatly.Seating;

namespace Seatly.Tests;

/// <summary>
/// The exact moments when holds expire and sales open and end. In PostgreSQL now() does not move during a transaction,
/// so each test sets a time relative to now() and tries a hold in the same transaction, without waiting.
/// </summary>
[Collection(SeatlyAppCollection.Name)]
public class HoldTimeTests(SeatlyApp app)
{
    private static readonly TimeSpan Smallest = TimeSpan.FromMicroseconds(1);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public Task AHeldSeatIsFreeFromExactlyItsExpiryTime()
    {
        return InTransactionAsync(async (transaction, eventId, holdAsync) =>
        {
            const string setExpiry = "UPDATE seating.seats SET hold_expires_at = now() + $2 WHERE event_id = $1";
            Assert.IsType<HoldResult.Held>(await holdAsync());

            await SetTimeAsync(transaction, setExpiry, eventId, Smallest);
            Assert.IsType<HoldResult.SeatsTaken>(await holdAsync());

            await SetTimeAsync(transaction, setExpiry, eventId, TimeSpan.Zero);
            Assert.IsType<HoldResult.Held>(await holdAsync());
        });
    }

    [Fact]
    public Task TheSaleIsOpenFromExactlyItsOpeningTime()
    {
        return InTransactionAsync(async (transaction, eventId, holdAsync) =>
        {
            const string setOpening = "UPDATE seating.events SET on_sale_at = now() + $2 WHERE id = $1";

            await SetTimeAsync(transaction, setOpening, eventId, Smallest);
            Assert.IsType<HoldResult.NotOnSaleYet>(await holdAsync());

            await SetTimeAsync(transaction, setOpening, eventId, TimeSpan.Zero);
            Assert.IsType<HoldResult.Held>(await holdAsync());
        });
    }

    [Fact]
    public Task TheSaleEndsAtExactlyTheStartOfTheEvent()
    {
        return InTransactionAsync(async (transaction, eventId, holdAsync) =>
        {
            const string setStart = "UPDATE seating.events SET starts_at = now() + $2 WHERE id = $1";

            await SetTimeAsync(transaction, setStart, eventId, TimeSpan.Zero);
            Assert.IsType<HoldResult.SaleEnded>(await holdAsync());

            await SetTimeAsync(transaction, setStart, eventId, Smallest);
            Assert.IsType<HoldResult.Held>(await holdAsync());
        });
    }

    [Fact]
    public Task ASeatWithAnOwnerButNoExpiryTimeIsNeverFree()
    {
        return InTransactionAsync(async (transaction, eventId, holdAsync) =>
        {
            Assert.IsType<HoldResult.Held>(await holdAsync());

            await using NpgsqlCommand command = new(
                "UPDATE seating.seats SET hold_expires_at = NULL WHERE event_id = $1", transaction.Connection, transaction);
            command.Parameters.Add(new() { Value = eventId });
            await command.ExecuteNonQueryAsync(Cancellation);

            Assert.IsType<HoldResult.SeatsTaken>(await holdAsync());
        });
    }

    private static async Task SetTimeAsync(NpgsqlTransaction transaction, string sql, Guid eventId, TimeSpan fromNow)
    {
        await using NpgsqlCommand command = new(sql, transaction.Connection, transaction);
        command.Parameters.Add(new() { Value = eventId });
        command.Parameters.Add(new() { Value = fromNow });
        Assert.Equal(1, await command.ExecuteNonQueryAsync(Cancellation));
    }

    private async Task InTransactionAsync(Func<NpgsqlTransaction, Guid, Func<Task<HoldResult>>, Task> test)
    {
        Guid eventId = await app.CreateEventAsync(seatsPerRow: 1);
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        SeatHolds seatHolds = scope.ServiceProvider.GetRequiredService<SeatHolds>();
        NpgsqlConnection connection = scope.ServiceProvider.GetRequiredService<NpgsqlConnection>();
        await connection.OpenAsync(Cancellation);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(Cancellation);

        await test(
            transaction,
            eventId,
            () => seatHolds.TryHoldAsync(transaction, eventId, [new Seat(1, 1)], Cancellation));
    }
}