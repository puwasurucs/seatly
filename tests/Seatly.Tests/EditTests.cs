using System.Net;
using System.Security.Claims;

using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Seatly.Events;
using Seatly.Seating;

namespace Seatly.Tests;

/// <summary>Changes to a published event, and the rules from ADR 13.</summary>
[Collection(SeatlyAppCollection.Name)]
public class EditTests(SeatlyApp app)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnEditChangesBothCopies()
    {
        (ClaimsPrincipal owner, PublishedEvent published) = await PublishAsync();
        EventEdit edit = CreateEdit(published) with { Name = "New name", StartsAt = published.StartsAt.AddHours(2) };

        Assert.IsType<EventEditResult.Saved>(await SaveAsync(owner, edit));

        Assert.Equal(("New name", edit.StartsAt), await ReadAsync("events", edit.Id));
        Assert.Equal(("New name", edit.StartsAt), await ReadAsync("seating", edit.Id));
    }

    [Fact]
    public async Task AFailureInSeatingLeavesBothCopiesUnchanged()
    {
        (ClaimsPrincipal owner, PublishedEvent published) = await PublishAsync();
        await app.RunSqlAsync(
            $"""
            CREATE FUNCTION seating.fail_edit_for_test() RETURNS trigger LANGUAGE plpgsql AS
            'BEGIN RAISE EXCEPTION ''Failed on purpose.''; END';
            CREATE TRIGGER fail_edit_for_test BEFORE UPDATE ON seating.events FOR EACH ROW
            WHEN (NEW.id = '{published.Id}') EXECUTE FUNCTION seating.fail_edit_for_test();
            """);
        try
        {
            await Assert.ThrowsAsync<PostgresException>(
                () => SaveAsync(owner, CreateEdit(published) with { Name = "New name" }));
        }
        finally
        {
            await app.RunSqlAsync(
                "DROP TRIGGER fail_edit_for_test ON seating.events; DROP FUNCTION seating.fail_edit_for_test();");
        }

        Assert.Equal((published.Name, published.StartsAt), await ReadAsync("events", published.Id));
        Assert.Equal((published.Name, published.StartsAt), await ReadAsync("seating", published.Id));
    }

    [Fact]
    public async Task NothingIsSavedWhenSeatingHasNoCopy()
    {
        (ClaimsPrincipal owner, Guid id) = await InsertWithoutSeatingAsync(startsIn: "1 day");
        PublishedEvent published = await FindAsync(id);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => SaveAsync(owner, CreateEdit(published) with { Name = "New name" }));

        Assert.Equal((published.Name, published.StartsAt), await ReadAsync("events", id));
    }

    [Fact]
    public async Task OnlyTheNameCanChangeAfterTheSaleHasOpened()
    {
        (ClaimsPrincipal owner, PublishedEvent published) = await PublishAsync(opensIn: TimeSpan.FromDays(-1));
        EventEdit edit = CreateEdit(published) with { Name = "New name" };

        Assert.IsType<EventEditResult.SaleHasOpened>(
            await SaveAsync(owner, edit with { StartsAt = published.StartsAt.AddHours(2) }));
        Assert.Equal((published.Name, published.StartsAt), await ReadAsync("events", edit.Id));

        Assert.IsType<EventEditResult.Saved>(await SaveAsync(owner, edit));
        Assert.Equal(("New name", published.StartsAt), await ReadAsync("seating", edit.Id));
    }

    [Fact]
    public async Task NothingCanChangeAfterTheEventHasStarted()
    {
        (ClaimsPrincipal owner, Guid id) = await InsertWithoutSeatingAsync(startsIn: "0");
        PublishedEvent published = await FindAsync(id);

        Assert.IsType<EventEditResult.EventHasStarted>(
            await SaveAsync(owner, CreateEdit(published) with { Name = "New name" }));
    }

    [Fact]
    public async Task AnEditThatWaitsUntilTheSaleOpensCannotChangeTheStart()
    {
        (ClaimsPrincipal owner, PublishedEvent published) = await PublishAsync(opensIn: TimeSpan.FromSeconds(3));
        await using NpgsqlConnection connection = await OpenConnectionAsync();
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(Cancellation);
        await ExecuteAsync(transaction, "SELECT 1 FROM events.events WHERE id = $1 FOR UPDATE", published.Id);

        Task<EventEditResult> save = Task.Run(
            () => SaveAsync(owner, CreateEdit(published) with { StartsAt = published.StartsAt.AddHours(2) }),
            Cancellation);

        // Without this, the edit could start after the opening, and the test would prove nothing.
        int processId = connection.ProcessID;
        await WaitUntilAsync(
            """
            SELECT EXISTS (
                SELECT 1 FROM pg_stat_activity AS a, events.events AS e
                WHERE $1 = ANY (pg_blocking_pids(a.pid)) AND e.id = $2 AND a.xact_start < e.on_sale_at)
            """,
            processId,
            published.Id);
        await WaitUntilAsync("SELECT on_sale_at <= now() FROM events.events WHERE id = $1", published.Id);
        await transaction.CommitAsync(Cancellation);

        Assert.IsType<EventEditResult.SaleHasOpened>(await save);
        Assert.Equal((published.Name, published.StartsAt), await ReadAsync("events", published.Id));
    }

    [Fact]
    public async Task OnlyOneOfSeveralEditsOpenedAtTheSameTimeIsSaved()
    {
        (ClaimsPrincipal owner, PublishedEvent published) = await PublishAsync();

        await using NpgsqlConnection connection = await OpenConnectionAsync();
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(Cancellation);
        await ExecuteAsync(transaction, "SELECT 1 FROM events.events WHERE id = $1 FOR UPDATE", published.Id);

        Task<EventEditResult>[] saves = [.. Enumerable.Range(0, 6).Select(
            i => Task.Run(() => SaveAsync(owner, CreateEdit(published) with { Name = $"Name {i}" }), Cancellation))];

        // All of them must have started before the first one is saved. Otherwise they could run one after another.
        await WaitUntilAsync("SELECT count(*) = 6 FROM pg_stat_activity WHERE wait_event_type = 'Lock'");
        await transaction.CommitAsync(Cancellation);
        EventEditResult[] results = await Task.WhenAll(saves);

        int saved = Array.FindIndex(results, result => result is EventEditResult.Saved);
        Assert.Equal(5, results.Count(result => result is EventEditResult.ChangedByOthers));
        Assert.Equal(($"Name {saved}", published.StartsAt), await ReadAsync("events", published.Id));
        Assert.Equal(($"Name {saved}", published.StartsAt), await ReadAsync("seating", published.Id));
    }

    [Fact]
    public async Task AChangedStartTimeIsAlsoAChangeByOthers()
    {
        (ClaimsPrincipal owner, PublishedEvent published) = await PublishAsync();
        EventEdit first = CreateEdit(published) with { StartsAt = published.StartsAt.AddHours(2) };
        Assert.IsType<EventEditResult.Saved>(await SaveAsync(owner, first));

        Assert.IsType<EventEditResult.ChangedByOthers>(
            await SaveAsync(owner, CreateEdit(published) with { Name = "New name" }));
    }

    [Fact]
    public async Task SavingTheSameEditTwiceIsHarmless()
    {
        (ClaimsPrincipal owner, PublishedEvent published) = await PublishAsync();
        EventEdit edit = CreateEdit(published) with { Name = "New name" };

        Assert.IsType<EventEditResult.Saved>(await SaveAsync(owner, edit));
        Assert.IsType<EventEditResult.Saved>(await SaveAsync(owner, edit));
    }

    [Fact]
    public async Task AHoldDoesNotWaitForAnUnfinishedEdit()
    {
        (_, PublishedEvent published) = await PublishAsync(opensIn: TimeSpan.FromDays(-1));
        await using NpgsqlConnection connection = await OpenConnectionAsync();
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(Cancellation);
        await ExecuteAsync(transaction, "SELECT 1 FROM events.events WHERE id = $1 FOR NO KEY UPDATE", published.Id);
        await EventSeats.ChangeEventAsync(transaction, published.Id, "New name", published.StartsAt, Cancellation);

        HttpResponseMessage response = await app.CreateClient()
            .PostHoldAsync(published.Id, new Seat(1, 1)).WaitAsync(TimeSpan.FromSeconds(10), Cancellation);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task HoldsUseTheNewStartTime()
    {
        (_, PublishedEvent published) = await PublishAsync(opensIn: TimeSpan.FromDays(-1));
        await using (NpgsqlConnection connection = await OpenConnectionAsync())
        {
            await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(Cancellation);
            await EventSeats.ChangeEventAsync(
                transaction, published.Id, published.Name, DateTimeOffset.UtcNow.AddMinutes(-1), Cancellation);
            await transaction.CommitAsync(Cancellation);
        }

        HttpResponseMessage response = await app.CreateClient().PostHoldAsync(published.Id, new Seat(1, 1));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData(" ", 0, nameof(EventEdit.Name))]
    [InlineData("Winter\0Concert", 0, nameof(EventEdit.Name))]
    [InlineData("Winter Concert", -31, nameof(EventEdit.StartsAt))]
    [InlineData("Winter Concert", -29.5, nameof(EventEdit.StartsAt))]
    public async Task AnInvalidEditIsRefused(string name, double daysLater, string field)
    {
        (ClaimsPrincipal owner, PublishedEvent published) = await PublishAsync();

        EventEditResult result = await SaveAsync(
            owner, CreateEdit(published) with { Name = name, StartsAt = published.StartsAt.AddDays(daysLater) });

        Assert.Equal(field, Assert.Single(Assert.IsType<EventEditResult.Invalid>(result).Problems).Field);
        Assert.Equal((published.Name, published.StartsAt), await ReadAsync("events", published.Id));
    }

    [Fact]
    public async Task OnlyTheOwnerAndAdminsCanEdit()
    {
        (_, PublishedEvent published) = await PublishAsync();
        EventEdit edit = CreateEdit(published) with { Name = "New name" };

        Assert.IsType<EventEditResult.NotAllowed>(
            await SaveAsync(CreateUser(Guid.NewGuid(), UserRole.Organizer), edit));
        Assert.Equal((published.Name, published.StartsAt), await ReadAsync("events", edit.Id));

        ClaimsPrincipal admin = CreateUser(Guid.NewGuid(), UserRole.Admin);
        Assert.IsType<EventEditResult.Saved>(await SaveAsync(admin, edit));
        Assert.IsType<EventEditResult.NotFound>(await SaveAsync(admin, edit with { Id = Guid.NewGuid() }));
    }

    [Fact]
    public async Task TheListHasTheOwnersEventsWithUpcomingOnesFirst()
    {
        (Guid ownerId, string email) = await CreateOrganizerAsync();
        ClaimsPrincipal owner = CreateUser(ownerId, UserRole.Organizer);
        Guid startedFirst = await InsertWithoutSeatingAsync(ownerId, "-2 hours");
        Guid startedLast = await InsertWithoutSeatingAsync(ownerId, "-1 hour");
        Guid later = await InsertWithoutSeatingAsync(ownerId, "2 days");
        Guid sooner = await InsertWithoutSeatingAsync(ownerId, "1 day");
        (_, PublishedEvent other) = await PublishAsync();

        IReadOnlyList<OwnedEvent> own = await ListAsync(owner);
        IReadOnlyList<OwnedEvent> everyones = await ListAsync(CreateUser(Guid.NewGuid(), UserRole.Admin));

        Assert.Equal([sooner, later, startedLast, startedFirst], own.Select(e => e.Event.Id));
        Assert.All(own, e => Assert.Null(e.OrganizerEmail));
        Assert.Contains(everyones, e => e.Event.Id == other.Id);
        Assert.Equal(email, everyones.Single(e => e.Event.Id == sooner).OrganizerEmail);
    }

    private static EventEdit CreateEdit(PublishedEvent published)
    {
        return new(published.Id, published.Name, published.StartsAt, published.Name, published.StartsAt);
    }

    private static ClaimsPrincipal CreateUser(Guid id, UserRole role)
    {
        return new(new ClaimsIdentity(
            [new(ClaimTypes.NameIdentifier, id.ToString()), new(ClaimTypes.Role, role.ToString())], "Test"));
    }

    private static async Task ExecuteAsync(NpgsqlTransaction transaction, string sql, Guid id)
    {
        await using NpgsqlCommand command = new(sql, transaction.Connection, transaction);
        command.Parameters.Add(new() { Value = id });
        await command.ExecuteNonQueryAsync(Cancellation);
    }

    private async Task<(Guid Id, string Email)> CreateOrganizerAsync()
    {
        string email = await OrganizerBrowser.CreateUserAsync(app);

        return ((Guid)(await app.RunSqlAsync("SELECT id FROM events.users WHERE email = $1", email))!, email);
    }

    private async Task<(ClaimsPrincipal Owner, PublishedEvent Event)> PublishAsync(TimeSpan? opensIn = null)
    {
        (Guid ownerId, _) = await CreateOrganizerAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        NewEvent newEvent = new(
            Guid.CreateVersion7(),
            "Winter Concert",
            Country.Sweden,
            now.AddDays(30),
            now + (opensIn ?? TimeSpan.FromDays(1)),
            2,
            3,
            250);

        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            Assert.Empty(await scope.ServiceProvider.GetRequiredService<EventPublisher>()
                .PublishAsync(ownerId, newEvent, Cancellation));
        }

        return (CreateUser(ownerId, UserRole.Organizer), await FindAsync(newEvent.Id));
    }

    private async Task<(ClaimsPrincipal Owner, Guid Id)> InsertWithoutSeatingAsync(string startsIn)
    {
        (Guid ownerId, _) = await CreateOrganizerAsync();

        return (CreateUser(ownerId, UserRole.Organizer), await InsertWithoutSeatingAsync(ownerId, startsIn));
    }

    /// <summary>Publishing refuses an event that has already started, so this does not use it.</summary>
    private async Task<Guid> InsertWithoutSeatingAsync(Guid ownerId, string startsIn)
    {
        Guid id = Guid.CreateVersion7();
        await app.RunSqlAsync(
            """
            INSERT INTO events.events
                (id, organizer_id, name, country, starts_at, on_sale_at, row_count, seats_per_row, price)
            VALUES ($1, $2, 'Inserted', 'Sweden', now() + $3::interval, now() - interval '1 day', 1, 1, 1)
            """,
            id,
            ownerId,
            startsIn);

        return id;
    }

    private async Task<PublishedEvent> FindAsync(Guid id)
    {
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

        return (await scope.ServiceProvider.GetRequiredService<PublishedEvents>().FindAsync(id, Cancellation))!;
    }

    private async Task<IReadOnlyList<OwnedEvent>> ListAsync(ClaimsPrincipal user)
    {
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<PublishedEvents>().ListOwnedAsync(user, Cancellation);
    }

    private async Task<EventEditResult> SaveAsync(ClaimsPrincipal user, EventEdit edit)
    {
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<EventEditor>().SaveAsync(user, edit, Cancellation);
    }

    private async Task<(string Name, DateTimeOffset StartsAt)> ReadAsync(string schema, Guid id)
    {
        string name = (string)(await app.RunSqlAsync($"SELECT name FROM {schema}.events WHERE id = $1", id))!;
        DateTime startsAt = (DateTime)(await app.RunSqlAsync($"SELECT starts_at FROM {schema}.events WHERE id = $1", id))!;

        return (name, startsAt);
    }

    private async Task<NpgsqlConnection> OpenConnectionAsync()
    {
        NpgsqlConnection connection = new(app.ConnectionString);
        await connection.OpenAsync(Cancellation);

        return connection;
    }

    private async Task WaitUntilAsync(string sql, params object[] parameters)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        while (await app.RunSqlAsync(sql, parameters) is not true)
        {
            await Task.Delay(50, timeout.Token);
        }
    }
}