using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Seatly.Events;
using Seatly.Seating;

namespace Seatly.Tests;

[Collection(SeatlyAppCollection.Name)]
public class PublishTests(SeatlyApp app)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AFailureHalfwayLeavesNothingAndTheNextTryWorks()
    {
        Guid organizerId = await CreateOrganizerAsync();
        NewEvent newEvent = CreateEvent();
        await app.RunSqlAsync(
            $"""
            CREATE FUNCTION seating.fail_for_test() RETURNS trigger LANGUAGE plpgsql AS
            'BEGIN RAISE EXCEPTION ''Failed on purpose.''; END';
            CREATE TRIGGER fail_for_test BEFORE INSERT ON seating.seats FOR EACH ROW
            WHEN (NEW.event_id = '{newEvent.Id}' AND NEW.row_number = 2) EXECUTE FUNCTION seating.fail_for_test();
            """);
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => PublishAsync(organizerId, newEvent));
        }
        finally
        {
            await app.RunSqlAsync(
                "DROP TRIGGER fail_for_test ON seating.seats; DROP FUNCTION seating.fail_for_test();");
        }

        Assert.Equal((0, 0, 0), await app.CountAsync(newEvent.Id));

        Assert.Empty(await PublishAsync(organizerId, newEvent));
        Assert.Equal((1, 1, 6), await app.CountAsync(newEvent.Id));
    }

    [Fact]
    public async Task PublishingTheSameEventAtTheSameTimeCreatesItOnce()
    {
        Guid organizerId = await CreateOrganizerAsync();
        NewEvent newEvent = CreateEvent();

        IReadOnlyList<EventProblem>[] results = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => Task.Run(() => PublishAsync(organizerId, newEvent))));

        Assert.All(results, Assert.Empty);
        Assert.Equal((1, 1, 6), await app.CountAsync(newEvent.Id));
    }

    [Theory]
    [InlineData("UPDATE events.events SET price = price + 1 WHERE id = $1")]
    [InlineData("UPDATE events.events SET on_sale_at = on_sale_at - interval '1 hour', name = 'Changed' WHERE id = $1")]
    [InlineData("UPDATE events.events SET country = 'SriLanka' WHERE id = $1")]
    [InlineData("UPDATE events.events SET row_count = row_count + 1 WHERE id = $1")]
    [InlineData("UPDATE events.events SET seats_per_row = seats_per_row + 1 WHERE id = $1")]
    [InlineData("UPDATE events.events SET published_at = now() - interval '1 day' WHERE id = $1")]
    [InlineData("UPDATE seating.events SET price = price + 1 WHERE id = $1")]
    [InlineData("UPDATE seating.events SET on_sale_at = on_sale_at - interval '1 hour', name = 'Changed' WHERE id = $1")]
    [InlineData("UPDATE seating.events SET country = 'SriLanka' WHERE id = $1")]
    [InlineData("DELETE FROM events.events WHERE id = $1")]
    [InlineData("DELETE FROM seating.events WHERE id = $1")]
    public async Task TheFixedDetailsOfAPublishedEventCannotChange(string sql)
    {
        NewEvent newEvent = CreateEvent();
        await PublishAsync(await CreateOrganizerAsync(), newEvent);

        PostgresException exception =
            await Assert.ThrowsAsync<PostgresException>(() => app.RunSqlAsync(sql, newEvent.Id));

        Assert.Contains("Only the name and start time", exception.MessageText);
    }

    public static TheoryData<string, NewEvent> InvalidEvents => new()
    {
        { nameof(NewEvent.Name), CreateEvent() with { Name = " " } },
        { nameof(NewEvent.Name), CreateEvent() with { Name = new string('a', 101) } },
        { nameof(NewEvent.Name), CreateEvent() with { Name = "Winter\0Concert" } },
        { nameof(NewEvent.StartsAt), CreateEvent() with { StartsAt = DateTimeOffset.UtcNow.AddMinutes(-1) } },
        { nameof(NewEvent.OnSaleAt), CreateEvent() with { OnSaleAt = CreateEvent().StartsAt.AddDays(1) } },
        { nameof(NewEvent.Rows), CreateEvent() with { Rows = 0 } },
        { nameof(NewEvent.SeatsPerRow), CreateEvent() with { SeatsPerRow = -1 } },
        { nameof(NewEvent.Rows), CreateEvent() with { Rows = 101, SeatsPerRow = 100 } },
        // As an int, the product is 0.
        { nameof(NewEvent.Rows), CreateEvent() with { Rows = 65_536, SeatsPerRow = 65_536 } },
        { nameof(NewEvent.Price), CreateEvent() with { Price = 0 } },
        { nameof(NewEvent.Price), CreateEvent() with { Price = 100_001 } },
        { nameof(NewEvent.Price), CreateEvent() with { Country = Country.SriLanka, Price = 1_000_001 } },
    };

    [Theory]
    [MemberData(nameof(InvalidEvents), DisableDiscoveryEnumeration = true)]
    public async Task AnInvalidEventIsRefused(string field, NewEvent newEvent)
    {
        IReadOnlyList<EventProblem> problems = await PublishAsync(await CreateOrganizerAsync(), newEvent);

        Assert.Equal(field, problems[0].Field);
        Assert.Equal((0, 0, 0), await app.CountAsync(newEvent.Id));
    }

    [Fact]
    public async Task TheLargestEventIsAccepted()
    {
        NewEvent newEvent = CreateEvent() with
        {
            Name = new string('å', 100),
            Rows = 100,
            SeatsPerRow = 100,
            Country = Country.SriLanka,
            Price = 1_000_000,
        };

        Assert.Empty(await PublishAsync(await CreateOrganizerAsync(), newEvent));
        Assert.Equal((1, 1, 10_000), await app.CountAsync(newEvent.Id));
    }

    [Fact]
    public async Task TheListHasUpcomingEventsWithTheSoonestFirst()
    {
        Guid organizerId = await CreateOrganizerAsync();
        NewEvent later = CreateEvent() with { StartsAt = CreateEvent().StartsAt.AddDays(2) };
        NewEvent sooner = CreateEvent() with { OnSaleAt = DateTimeOffset.UtcNow.AddHours(1) };
        await PublishAsync(organizerId, later);
        await PublishAsync(organizerId, sooner);
        Guid started = Guid.CreateVersion7();
        await app.RunSqlAsync(
            """
            INSERT INTO events.events
                (id, organizer_id, name, country, starts_at, on_sale_at, row_count, seats_per_row, price)
            VALUES ($1, $2, 'Started', 'Sweden', now(), now() - interval '1 day', 1, 1, 1)
            """,
            started,
            organizerId);

        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        IReadOnlyList<PublishedEvent> events =
            await scope.ServiceProvider.GetRequiredService<PublishedEvents>().ListUpcomingAsync(Cancellation);

        Assert.Equal(
            [(sooner.Id, SaleStatus.NotOpenYet), (later.Id, SaleStatus.Open)],
            events.Where(e => e.Id == sooner.Id || e.Id == later.Id || e.Id == started).Select(e => (e.Id, e.Status)));
    }

    private static NewEvent CreateEvent()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        return new(Guid.CreateVersion7(), "Winter Concert", Country.Sweden, now.AddDays(30), now.AddDays(-1), 2, 3, 250);
    }

    private async Task<Guid> CreateOrganizerAsync()
    {
        string email = await OrganizerBrowser.CreateUserAsync(app);

        return (Guid)(await app.RunSqlAsync("SELECT id FROM events.users WHERE email = $1", email))!;
    }

    private async Task<IReadOnlyList<EventProblem>> PublishAsync(Guid organizerId, NewEvent newEvent)
    {
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<EventPublisher>()
            .PublishAsync(organizerId, newEvent, Cancellation);
    }
}