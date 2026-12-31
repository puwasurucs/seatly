using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Seatly.Seating;
using Seatly.Seating.Data;

namespace Seatly.Tests;

[Collection(SeatlyAppCollection.Name)]
public class HoldTests(SeatlyApp app)
{
    private static readonly TimeSpan OneHour = TimeSpan.FromHours(1);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task HoldingSeatsStoresTheHoldAndItsSeats()
    {
        Guid eventId = await app.CreateEventAsync();

        HttpResponseMessage response = await app.CreateClient().PostHoldAsync(eventId, new(1, 3), new(1, 2));

        JsonElement json = await response.ReadJsonAsync(HttpStatusCode.Created);
        Guid holdId = json.GetProperty("holdId").GetGuid();
        Assert.Equal($"/holds/{holdId}", response.Headers.Location?.ToString());

        HoldRecord hold = await GetHoldAsync(holdId);
        Assert.Equal(eventId, hold.EventId);
        Assert.Equal(json.GetProperty("expiresAt").GetDateTimeOffset(), hold.ExpiresAt);

        SeatRecord[] seats = await GetSeatsAsync(eventId);
        Assert.Equal([null, holdId, holdId, null], seats.Select(seat => seat.HoldId));
        Assert.Equal([null, hold.ExpiresAt, hold.ExpiresAt, null], seats.Select(seat => seat.HoldExpiresAt));
    }

    [Fact]
    public async Task TheSecretIsOnlyInTheCookie()
    {
        Guid eventId = await app.CreateEventAsync();

        HttpResponseMessage response = await app.CreateClient().PostHoldAsync(eventId, new Seat(1, 1));

        Guid holdId = await response.ReadHoldIdAsync();
        string[] cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).Split("; ");
        Assert.Equal([$"path=/holds/{holdId}", "secure", "samesite=lax", "httponly"], cookie[1..]);

        string secret = cookie[0]["seatly-hold=".Length..];
        Assert.Matches("^[0-9a-f]{64}$", secret);
        Assert.Equal(SHA256.HashData(Encoding.ASCII.GetBytes(secret)), (await GetHoldAsync(holdId)).SecretHash);
        Assert.DoesNotContain(secret, await response.Content.ReadAsStringAsync(Cancellation));
        Assert.DoesNotContain(secret, new HoldResult.Held(holdId, secret, default).ToString());
    }

    [Fact]
    public async Task OneTakenSeatRefusesTheWholeSelection()
    {
        Guid eventId = await app.CreateEventAsync();
        HttpClient client = app.CreateClient();
        Guid firstHold = await (await client.PostHoldAsync(eventId, new Seat(1, 2))).ReadHoldIdAsync();

        HttpResponseMessage response = await client.PostHoldAsync(eventId, new(1, 1), new(1, 2), new(1, 3));

        JsonElement json = await response.ReadJsonAsync(HttpStatusCode.Conflict);
        Assert.Equal("seats-taken", json.GetProperty("code").GetString());
        Assert.Equal([new Seat(1, 2)], json.GetSeats());
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Equal([null, firstHold, null, null], (await GetSeatsAsync(eventId)).Select(seat => seat.HoldId));
    }

    [Fact]
    public async Task ASeatThatDoesNotExistCannotBeHeld()
    {
        Guid eventId = await app.CreateEventAsync();

        HttpResponseMessage response = await app.CreateClient().PostHoldAsync(eventId, new(1, 1), new(9, 9));

        Assert.Equal([new Seat(9, 9)], (await response.ReadJsonAsync(HttpStatusCode.Conflict)).GetSeats());
        Assert.All(await GetSeatsAsync(eventId), seat => Assert.Null(seat.HoldId));
    }

    [Fact]
    public async Task HoldsAreRefusedBeforeTheSaleOpens()
    {
        Guid eventId = await app.CreateEventAsync(opensIn: OneHour, startsIn: 2 * OneHour);

        HttpResponseMessage response = await app.CreateClient().PostHoldAsync(eventId, new Seat(1, 1));

        JsonElement json = await response.ReadJsonAsync(HttpStatusCode.Conflict);
        Assert.Equal("not-on-sale-yet", json.GetProperty("code").GetString());
        Assert.True(json.GetProperty("onSaleAt").GetDateTimeOffset() > DateTimeOffset.UtcNow);
        Assert.All(await GetSeatsAsync(eventId), seat => Assert.Null(seat.HoldId));
    }

    [Fact]
    public async Task HoldsAreRefusedAfterTheEventStarts()
    {
        Guid eventId = await app.CreateEventAsync(opensIn: -2 * OneHour, startsIn: -OneHour);

        HttpResponseMessage response = await app.CreateClient().PostHoldAsync(eventId, new Seat(1, 1));

        JsonElement json = await response.ReadJsonAsync(HttpStatusCode.Conflict);
        Assert.Equal("sale-ended", json.GetProperty("code").GetString());
        Assert.All(await GetSeatsAsync(eventId), seat => Assert.Null(seat.HoldId));
    }

    [Fact]
    public async Task AnUnknownEventIsNotFound()
    {
        HttpResponseMessage response = await app.CreateClient().PostHoldAsync(Guid.NewGuid(), new Seat(1, 1));

        await response.ReadJsonAsync(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("""{ "seats": [] }""")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("""{ "seats": [null] }""")]
    [InlineData("""{ "seats": [{ "row": 0, "number": 1 }] }""")]
    [InlineData("""{ "seats": [{ "row": 1 }] }""")]
    [InlineData("""{ "seats": [{ "row": 1, "number": 1 }, { "row": 1, "number": 1 }] }""")]
    [InlineData(
        """
        { "seats": [{ "row": 1, "number": 1 }, { "row": 1, "number": 2 }, { "row": 1, "number": 3 },
                    { "row": 1, "number": 4 }, { "row": 1, "number": 5 }] }
        """)]
    [InlineData("not JSON")]
    [InlineData("")]
    public async Task AnInvalidSelectionIsABadRequest(string body)
    {
        Guid eventId = await app.CreateEventAsync(seatsPerRow: 5);
        using StringContent content = new(body, Encoding.UTF8, "application/json");

        HttpResponseMessage response =
            await app.CreateClient().PostAsync($"/events/{eventId}/holds", content, Cancellation);

        await response.ReadJsonAsync(HttpStatusCode.BadRequest);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.All(await GetSeatsAsync(eventId), seat => Assert.Null(seat.HoldId));
    }

    [Fact]
    public async Task OnlyJsonIsAccepted()
    {
        using FormUrlEncodedContent content = new([new("seats", "1")]);

        HttpResponseMessage response =
            await app.CreateClient().PostAsync($"/events/{Guid.NewGuid()}/holds", content, Cancellation);

        await response.ReadJsonAsync(HttpStatusCode.UnsupportedMediaType);
    }

    [Fact]
    public async Task ChangingTheDurationAffectsOnlyNewHolds()
    {
        Guid eventId = await app.CreateEventAsync();
        await using WebApplicationFactory<Program> appWithLongerHolds = app.WithWebHostBuilder(
            builder => builder.UseSetting("Holds:Duration", "00:20:00"));

        DateTimeOffset before = DateTimeOffset.UtcNow;
        Guid oldHold = await (await app.CreateClient().PostHoldAsync(eventId, new Seat(1, 1))).ReadHoldIdAsync();
        DateTimeOffset oldExpiry = (await GetHoldAsync(oldHold)).ExpiresAt;
        Guid newHold = await (await appWithLongerHolds.CreateClient().PostHoldAsync(eventId, new Seat(1, 2)))
            .ReadHoldIdAsync();

        // Generous, because the container's clock can differ from this computer's.
        TimeSpan tolerance = TimeSpan.FromMinutes(2);
        Assert.Equal(before.AddMinutes(5), oldExpiry, tolerance);
        Assert.Equal(before.AddMinutes(20), (await GetHoldAsync(newHold)).ExpiresAt, tolerance);
        Assert.Equal(oldExpiry, (await GetHoldAsync(oldHold)).ExpiresAt);
        Assert.Equal(oldExpiry, (await GetSeatsAsync(eventId))[0].HoldExpiresAt);
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:05:00")]
    public async Task TheAppDoesNotStartWithAnInvalidDuration(string duration)
    {
        await using WebApplicationFactory<Program> invalidApp = app.WithWebHostBuilder(
            builder => builder.UseSetting("Holds:Duration", duration));

        Assert.Throws<OptionsValidationException>(invalidApp.CreateClient);
    }

    private async Task<HoldRecord> GetHoldAsync(Guid holdId)
    {
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<SeatingDbContext>()
            .Set<HoldRecord>().SingleAsync(hold => hold.Id == holdId, Cancellation);
    }

    private async Task<SeatRecord[]> GetSeatsAsync(Guid eventId)
    {
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<SeatingDbContext>()
            .Set<SeatRecord>()
            .Where(seat => seat.EventId == eventId)
            .OrderBy(seat => seat.RowNumber).ThenBy(seat => seat.SeatNumber)
            .ToArrayAsync(Cancellation);
    }
}