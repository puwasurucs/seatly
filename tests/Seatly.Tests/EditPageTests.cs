using System.Net;

using Seatly.Events;

namespace Seatly.Tests;

/// <summary>The list of an organizer's events and the page to edit one.</summary>
[Collection(SeatlyAppCollection.Name)]
public class EditPageTests(SeatlyApp app)
{
    private static readonly string NextYear = $"{DateTime.UtcNow.Year + 1}";

    [Fact]
    public async Task AnOrganizerEditsAnEventFromTheList()
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        Guid id = await organizer.PublishEventAsync(CreateUpcoming("Old name"));
        string list = await (await organizer.GetAsync("/organizer/events")).ReadPageAsync();
        Assert.Contains("Old name", list);
        Assert.Contains($"/organizer/events/{id}/edit", list);
        Assert.DoesNotContain("are saved", list);

        string form = await (await organizer.OpenEditAsync(id)).ReadPageAsync();
        Assert.Contains("value=\"Old name\"", form);
        Assert.Contains("-12-12T19:00", form);
        Assert.Contains("2 rows of 3, 6 in total", form);
        HttpResponseMessage saved = await organizer.SubmitEditAsync(form, id, " New name ", $"{NextYear}-12-13T20:00");

        saved.AssertRedirectsTo("/organizer/events");
        string after = await (await organizer.GetAsync(saved.Headers.Location!.ToString())).ReadPageAsync();
        Assert.Contains("Your changes to New name are saved.", after);
        Assert.Contains("13 December", after);

        // The typed time is for the event's country, five and a half hours ahead of UTC.
        Assert.Equal("New name 14:30", await app.RunSqlAsync(
            "SELECT name || ' ' || to_char(starts_at AT TIME ZONE 'UTC', 'HH24:MI') FROM seating.events WHERE id = $1", id));
    }

    [Fact]
    public async Task OnlyTheNameIsInTheFormAfterTheSaleHasOpened()
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        Guid id = await organizer.PublishEventAsync(OrganizerBrowser.CreateDetails("Old name"));

        string form = await (await organizer.OpenEditAsync(id)).ReadPageAsync();
        Assert.DoesNotContain("Input.StartsAt", form);
        Assert.Contains("because the sale has opened", form);

        // As from a form that was opened before the sale.
        string refused = await (await organizer.SubmitEditAsync(form, id, "New name", $"{NextYear}-12-13T20:00")).ReadPageAsync();
        Assert.Contains("the start time can no longer change", refused);

        (await organizer.SubmitEditAsync(form, id, "New name")).AssertRedirectsTo("/organizer/events");
        Assert.Equal("New name", await app.RunSqlAsync("SELECT name FROM seating.events WHERE id = $1", id));
    }

    [Fact]
    public async Task AChangeBySomeoneElseIsShownAndNotOverwritten()
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        OrganizerBrowser admin = await OrganizerBrowser.SignInAsNewUserAsync(app, UserRole.Admin);
        Guid id = await organizer.PublishEventAsync(CreateUpcoming("Old name"));
        string form = await (await organizer.OpenEditAsync(id)).ReadPageAsync();
        string adminForm = await (await admin.OpenEditAsync(id)).ReadPageAsync();
        string startsAt = $"{NextYear}-12-12T19:00";
        (await admin.SubmitEditAsync(adminForm, id, "Name by admin", startsAt)).AssertRedirectsTo("/organizer/events");

        string refused = await (await organizer.SubmitEditAsync(form, id, "My name", startsAt)).ReadPageAsync();

        Assert.Contains("Someone else changed this event", refused);
        Assert.Contains("value=\"Name by admin\"", refused);
        Assert.DoesNotContain("My name", refused);

        // The page now has the current details, so the next try is saved.
        (await organizer.SubmitEditAsync(refused, id, "My name", startsAt)).AssertRedirectsTo("/organizer/events");
    }

    [Theory]
    [InlineData("", "-12-13T20:00", "Enter a name.")]
    [InlineData("New name", null, "Enter when the event starts.")]
    [InlineData("New name", "-01-10T20:00", "must start after the sale opens")]
    public async Task AMistakeIsExplained(string name, string? startsAt, string expected)
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        Guid id = await organizer.PublishEventAsync(CreateUpcoming("Old name"));
        string form = await (await organizer.OpenEditAsync(id)).ReadPageAsync();

        string page = await (await organizer.SubmitEditAsync(
            form, id, name, startsAt is null ? null : NextYear + startsAt)).ReadPageAsync();

        Assert.Contains("Error: Edit event", page);
        Assert.Matches($"class=\"validation-message\"[^>]*>[^<]*{expected}", page);

        // A correction on the page with the mistake must still know the details that the form was opened with.
        (await organizer.SubmitEditAsync(page, id, "New name", $"{NextYear}-12-13T20:00"))
            .AssertRedirectsTo("/organizer/events");
    }

    [Fact]
    public async Task ATimeThatTheClocksSkipIsRefused()
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        Dictionary<string, string> details = CreateUpcoming("Old name");
        details["Input.Country"] = "Sweden";
        Guid id = await organizer.PublishEventAsync(details);
        string form = await (await organizer.OpenEditAsync(id)).ReadPageAsync();
        DateTime lastOfMarch = new(DateTime.UtcNow.Year + 1, 3, 31);
        DateTime lastSunday = lastOfMarch.AddDays(-(int)lastOfMarch.DayOfWeek);

        string page = await (await organizer.SubmitEditAsync(
            form, id, "New name", $"{lastSunday:yyyy-MM-dd}T02:30")).ReadPageAsync();

        Assert.Contains("The clocks change at this time.", page);
    }

    [Fact]
    public async Task OnlyTheOwnerAndAdminsSeeAndEditAnEvent()
    {
        OrganizerBrowser owner = await OrganizerBrowser.SignInAsNewUserAsync(app);
        OrganizerBrowser other = await OrganizerBrowser.SignInAsNewUserAsync(app);
        OrganizerBrowser admin = await OrganizerBrowser.SignInAsNewUserAsync(app, UserRole.Admin);
        OrganizerBrowser stranger = new(app);
        string name = $"{Guid.NewGuid():N}";
        Guid id = await owner.PublishEventAsync(OrganizerBrowser.CreateDetails(name));
        string form = await (await owner.OpenEditAsync(id)).ReadPageAsync();

        Assert.DoesNotContain(name, await (await other.GetAsync("/organizer/events")).ReadPageAsync());
        string adminList = await (await admin.GetAsync("/organizer/events")).ReadPageAsync();
        Assert.Contains(name, adminList);
        Assert.Contains("Organizer: ", adminList);

        string refused = await (await other.OpenEditAsync(id)).ReadPageAsync(HttpStatusCode.Forbidden);
        Assert.Contains("Access denied", refused);
        Assert.DoesNotContain(name, refused);
        await other.SubmitEditAsync(form, id, "Stolen");
        (await stranger.OpenEditAsync(id)).AssertRedirectsTo("/organizer/sign-in");
        (await stranger.GetAsync("/organizer/events")).AssertRedirectsTo("/organizer/sign-in");
        (await stranger.SubmitEditAsync(form, id, "Stolen")).AssertRedirectsTo("/organizer/sign-in");

        Assert.Equal(name, await app.RunSqlAsync("SELECT name FROM events.events WHERE id = $1", id));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.OpenEditAsync(Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task AStartedEventStaysInTheListWithoutAForm()
    {
        string email = await OrganizerBrowser.CreateUserAsync(app);
        OrganizerBrowser organizer = new(app);
        await organizer.SignInAsync(email);
        Assert.Contains("There are no events yet.", await (await organizer.GetAsync("/organizer/events")).ReadPageAsync());
        Guid id = Guid.CreateVersion7();
        await app.RunSqlAsync(
            """
            INSERT INTO events.events
                (id, organizer_id, name, country, starts_at, on_sale_at, row_count, seats_per_row, price)
            SELECT $1, id, 'Started', 'Sweden', now(), now() - interval '1 day', 1, 1, 1 FROM events.users WHERE email = $2
            """,
            id,
            email);

        string list = await (await organizer.GetAsync("/organizer/events")).ReadPageAsync();
        string page = await (await organizer.OpenEditAsync(id)).ReadPageAsync();

        Assert.Contains("has started and cannot be edited", list);
        Assert.DoesNotContain($"{id}/edit", list);
        Assert.Contains("can no longer be edited", page);
        Assert.DoesNotContain("Input.Name", page);
    }

    private static Dictionary<string, string> CreateUpcoming(string name)
    {
        Dictionary<string, string> details = OrganizerBrowser.CreateDetails(name);
        details["Input.OnSaleAt"] = $"{NextYear}-01-11T10:00";

        return details;
    }
}