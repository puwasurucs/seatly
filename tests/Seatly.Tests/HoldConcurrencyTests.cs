using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;

using Microsoft.AspNetCore.Mvc.Testing;

using Npgsql;

using Seatly.Seating;

namespace Seatly.Tests;

[Collection(SeatlyAppCollection.Name)]
public class HoldConcurrencyTests(SeatlyApp app)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>
    /// A seat row stores only its last owner, so the database alone cannot show that a seat was sold twice.
    /// Comparing it with what each buyer was told can.
    /// </summary>
    [Fact]
    public async Task ManyOverlappingHoldsNeverShareOrSplitSeats()
    {
        const int attempts = 2000;
        const int rows = 4;
        const int seatsPerRow = 10;
        Guid eventId = await app.CreateEventAsync(rows, seatsPerRow);
        await using WebApplicationFactory<Program> secondCopy = app.WithWebHostBuilder(_ => { });
        HttpClient[] copies = [app.CreateClient(), secondCopy.CreateClient()];

        Random random = new(20261231);
        Seat[] allSeats =
        [
            .. from row in Enumerable.Range(1, rows)
               from number in Enumerable.Range(1, seatsPerRow)
               select new Seat(row, number),
        ];
        Seat[][] selections =
        [
            .. Enumerable.Range(0, attempts)
                .Select(_ => random.GetItems(allSeats, random.Next(1, 5)).Distinct().ToArray()),
        ];

        ConcurrentDictionary<Guid, Seat[]> held = [];
        ConcurrentBag<Seat> reportedTaken = [];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, attempts),
            new ParallelOptions { MaxDegreeOfParallelism = 100, CancellationToken = Cancellation },
            async (attempt, _) =>
            {
                Seat[] selection = selections[attempt];
                HttpResponseMessage response =
                    await copies[attempt % copies.Length].PostHoldAsync(eventId, selection);

                if (response.StatusCode == HttpStatusCode.Created)
                {
                    Assert.True(held.TryAdd(await response.ReadHoldIdAsync(), selection));
                    return;
                }

                foreach (Seat seat in (await response.ReadJsonAsync(HttpStatusCode.Conflict)).GetSeats())
                {
                    reportedTaken.Add(seat);
                }
            });

        Dictionary<Guid, Seat[]> stored = await GetHeldSeatsAsync(eventId);

        Assert.Equal(held.Keys.Order(), await GetHoldIdsAsync(eventId));
        Assert.All(held, hold => Assert.Equal(Order(hold.Value), Order(stored.GetValueOrDefault(hold.Key, []))));
        Assert.NotEmpty(reportedTaken);
        Assert.Empty(reportedTaken.Except(stored.Values.SelectMany(seats => seats)));
    }

    [Fact]
    public async Task TwoBuyersClaimingTheSameExpiredSeatHaveOneWinner()
    {
        Guid eventId = await app.CreateEventAsync(seatsPerRow: 1);
        await using WebApplicationFactory<Program> secondCopy = app.WithWebHostBuilder(_ => { });
        HttpClient[] copies = [app.CreateClient(), secondCopy.CreateClient()];
        Guid expiredHold = await (await copies[0].PostHoldAsync(eventId, new Seat(1, 1))).ReadHoldIdAsync();

        await using NpgsqlDataSource database = NpgsqlDataSource.Create(app.ConnectionString);
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(Cancellation);
        await using (NpgsqlCommand expire = new(
            "UPDATE seating.seats SET hold_expires_at = now() - interval '1 second' WHERE event_id = $1", connection))
        {
            expire.Parameters.Add(new() { Value = eventId });
            await expire.ExecuteNonQueryAsync(Cancellation);
        }

        // Locking the seat until both buyers wait for it makes their claims overlap every time.
        Task<HttpResponseMessage>[] claims;
        await using (NpgsqlTransaction transaction = await connection.BeginTransactionAsync(Cancellation))
        {
            await using NpgsqlCommand lockSeat = new(
                "SELECT 1 FROM seating.seats WHERE event_id = $1 FOR UPDATE", connection, transaction);
            lockSeat.Parameters.Add(new() { Value = eventId });
            await lockSeat.ExecuteNonQueryAsync(Cancellation);

            claims = [.. copies.Select(copy => copy.PostHoldAsync(eventId, new Seat(1, 1)))];
            await WaitForBlockedSessionsAsync(database, claims.Length);
        }

        HttpResponseMessage[] responses = await Task.WhenAll(claims);

        HttpResponseMessage winner = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Guid newHold = await winner.ReadHoldIdAsync();
        Assert.NotEqual(expiredHold, newHold);
        Assert.Equal([newHold], (await GetHeldSeatsAsync(eventId)).Keys);
    }

    [Fact]
    public async Task SeatsAreClaimedInSeatOrder()
    {
        Guid eventId = await app.CreateEventAsync(seatsPerRow: 2);
        await using NpgsqlDataSource database = NpgsqlDataSource.Create(app.ConnectionString);
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(Cancellation);
        Task<HttpResponseMessage> claim;

        await using (NpgsqlTransaction transaction = await connection.BeginTransactionAsync(Cancellation))
        {
            await LockSeatAsync(1);
            claim = app.CreateClient().PostHoldAsync(eventId, new(1, 2), new(1, 1));
            await WaitForBlockedSessionsAsync(database, 1);

            // Fails if the claim, which is waiting for seat 1, has already locked seat 2.
            await LockSeatAsync(2);

            async Task LockSeatAsync(int number)
            {
                await using NpgsqlCommand command = new(
                    "SELECT 1 FROM seating.seats WHERE event_id = $1 AND seat_number = $2 FOR UPDATE NOWAIT",
                    connection,
                    transaction);
                command.Parameters.Add(new() { Value = eventId });
                command.Parameters.Add(new() { Value = number });
                await command.ExecuteNonQueryAsync(Cancellation);
            }
        }

        await (await claim).ReadHoldIdAsync();
    }

    private static async Task WaitForBlockedSessionsAsync(NpgsqlDataSource database, int expected)
    {
        await using NpgsqlCommand command = database.CreateCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");
        long started = Stopwatch.GetTimestamp();
        while ((long)(await command.ExecuteScalarAsync(Cancellation))! < expected)
        {
            Assert.True(Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(20), "The claims never overlapped.");
            await Task.Delay(10, Cancellation);
        }
    }

    private static IEnumerable<Seat> Order(IEnumerable<Seat> seats)
    {
        return seats.OrderBy(seat => seat.Row).ThenBy(seat => seat.Number);
    }

    private async Task<Dictionary<Guid, Seat[]>> GetHeldSeatsAsync(Guid eventId)
    {
        await using NpgsqlDataSource database = NpgsqlDataSource.Create(app.ConnectionString);
        await using NpgsqlCommand command = database.CreateCommand(
            "SELECT hold_id, row_number, seat_number FROM seating.seats WHERE event_id = $1 AND hold_id IS NOT NULL");
        command.Parameters.Add(new() { Value = eventId });
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(Cancellation);

        List<(Guid HoldId, Seat Seat)> seats = [];
        while (await reader.ReadAsync(Cancellation))
        {
            seats.Add((reader.GetGuid(0), new Seat(reader.GetInt32(1), reader.GetInt32(2))));
        }

        return seats.GroupBy(row => row.HoldId, row => row.Seat).ToDictionary(group => group.Key, group => group.ToArray());
    }

    private async Task<List<Guid>> GetHoldIdsAsync(Guid eventId)
    {
        await using NpgsqlDataSource database = NpgsqlDataSource.Create(app.ConnectionString);
        await using NpgsqlCommand command = database.CreateCommand("SELECT id FROM seating.holds WHERE event_id = $1");
        command.Parameters.Add(new() { Value = eventId });
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(Cancellation);

        List<Guid> ids = [];
        while (await reader.ReadAsync(Cancellation))
        {
            ids.Add(reader.GetGuid(0));
        }

        return [.. ids.Order()];
    }
}