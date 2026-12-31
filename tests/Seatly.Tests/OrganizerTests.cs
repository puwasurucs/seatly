using System.Net;

using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Seatly.Events;
using Seatly.Seating;

namespace Seatly.Tests;

/// <summary>The organizer pages, from the sign-in to the first hold.</summary>
[Collection(SeatlyAppCollection.Name)]
public class OrganizerTests(SeatlyApp app)
{
    [Fact]
    public async Task AnOrganizerPublishesAnEventThatABuyerCanHold()
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        string name = $"Å & <b>Ö</b> {Guid.NewGuid():N}";

        string checkPage = await organizer.CheckEventAsync(OrganizerBrowser.CreateDetails(name));
        Assert.Contains("2 rows of 3, 6 in total", checkPage);
        Assert.Contains("12 December", checkPage);
        Assert.Contains("19:00", checkPage);

        Guid id = await organizer.PublishEventAsync(OrganizerBrowser.CreateDetails(name));
        string published = await (await organizer.GetAsync($"/organizer/events/{id}/published")).ReadPageAsync();
        Assert.Contains($"{name} is published", published);

        HttpClient buyer = app.CreateClient();
        string list = await buyer.GetStringAsync("/", TestContext.Current.CancellationToken);
        Assert.Contains(id.ToString(), list);
        Assert.DoesNotContain("<b>", list);
        Assert.Contains(name, await (await organizer.GetAsync($"/events/{id}")).ReadPageAsync());

        // Sri Lanka is five and a half hours ahead of UTC.
        Assert.Equal("13:30", await app.RunSqlAsync(
            "SELECT to_char(starts_at AT TIME ZONE 'UTC', 'HH24:MI') FROM seating.events WHERE id = $1", id));
        Assert.Equal(
            HttpStatusCode.Created, (await buyer.PostHoldAsync(id, new Seat(1, 1), new Seat(2, 3))).StatusCode);
    }

    [Fact]
    public async Task PublishingTwiceShowsTheSameEvent()
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        string checkPage = await organizer.CheckEventAsync(OrganizerBrowser.CreateDetails());

        HttpResponseMessage first = await organizer.SubmitCheckPageAsync(checkPage);
        HttpResponseMessage second = await organizer.SubmitCheckPageAsync(checkPage);

        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Equal(first.Headers.Location, second.Headers.Location);
    }

    [Fact]
    public async Task ChangeDetailsGoesBackToTheFilledInForm()
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        string checkPage = await organizer.CheckEventAsync(OrganizerBrowser.CreateDetails("Comedy Night"));

        string form = await (await organizer.SubmitCheckPageAsync(checkPage, "change")).ReadPageAsync();

        Assert.Contains("Check event", form);
        Assert.Contains("value=\"Comedy Night\"", form);
        Assert.Contains("-12-12T19:00", form);
        Assert.Contains("value=\"250\"", form);
    }

    [Fact]
    public async Task NobodyPublishesWithoutSigningIn()
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        string name = $"{Guid.NewGuid():N}";
        string checkPage = await organizer.CheckEventAsync(OrganizerBrowser.CreateDetails(name));
        OrganizerBrowser stranger = new(app);

        (await stranger.OpenNewEventAsync()).AssertRedirectsTo("/organizer/sign-in");
        (await stranger.SubmitCheckPageAsync(checkPage)).AssertRedirectsTo("/organizer/sign-in");

        Assert.Equal(0L, await app.RunSqlAsync("SELECT count(*) FROM events.events WHERE name = $1", name));
    }

    [Fact]
    public async Task ARemovedRoleAppliesToTheNextRequest()
    {
        string email = await OrganizerBrowser.CreateUserAsync(app);
        OrganizerBrowser browser = new(app);
        await browser.SignInAsync(email);
        string name = $"{Guid.NewGuid():N}";
        string checkPage = await browser.CheckEventAsync(OrganizerBrowser.CreateDetails(name));

        await app.RunSqlAsync(
            "DELETE FROM events.user_roles WHERE user_id = (SELECT id FROM events.users WHERE email = $1)", email);

        Assert.Contains(
            "Access denied", await (await browser.OpenNewEventAsync()).ReadPageAsync(HttpStatusCode.Forbidden));
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.SubmitCheckPageAsync(checkPage)).StatusCode);
        Assert.Equal(0L, await app.RunSqlAsync("SELECT count(*) FROM events.events WHERE name = $1", name));
    }

    [Fact]
    public async Task OnlyTheOwnerAndAdminsOpenAnEvent()
    {
        OrganizerBrowser owner = await OrganizerBrowser.SignInAsNewUserAsync(app);
        OrganizerBrowser other = await OrganizerBrowser.SignInAsNewUserAsync(app);
        OrganizerBrowser admin = await OrganizerBrowser.SignInAsNewUserAsync(app, UserRole.Admin);
        string path = $"/organizer/events/{await owner.PublishEventAsync(OrganizerBrowser.CreateDetails())}/published";

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(path)).StatusCode);
        string refused = await (await other.GetAsync(path)).ReadPageAsync(HttpStatusCode.Forbidden);
        Assert.Contains("Access denied", refused);
        Assert.DoesNotContain("is published", refused);
        (await new OrganizerBrowser(app).GetAsync(path)).AssertRedirectsTo("/organizer/sign-in");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DetailsFromAnotherOrganizerOrChangedDetailsAreRefused(bool tampered)
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        OrganizerBrowser sender = tampered ? organizer : await OrganizerBrowser.SignInAsNewUserAsync(app);
        string name = $"{Guid.NewGuid():N}";
        string checkPage = await organizer.CheckEventAsync(OrganizerBrowser.CreateDetails(name));
        if (tampered)
        {
            checkPage = checkPage.Replace("name=\"Sealed\" value=\"", "name=\"Sealed\" value=\"A");
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await sender.SubmitCheckPageAsync(checkPage)).StatusCode);
        Assert.Equal(0L, await app.RunSqlAsync("SELECT count(*) FROM events.events WHERE name = $1", name));
    }

    [Theory]
    [InlineData("Input.Rows", "101000", "at most 10,000 seats")]
    [InlineData("Input.Rows", "many", "Enter the number of rows.")]
    [InlineData("Input.Price", "2.5", "Enter a price without decimals.")]
    [InlineData("Input.Country", "", "Choose a country.")]
    [InlineData("Input.Country", "7", "Choose a country.")]
    [InlineData("Input.Name", "", "Enter a name.")]
    [InlineData("Input.StartsAt", "0001-01-01T00:00", "Enter a date after the year 2000.")]
    [InlineData("Input.StartsAt", "tomorrow", "Enter when the event starts.")]
    [InlineData("Input.StartsAt", "2026-01-12T19:00", "must start in the future")]
    public async Task AMistakeInTheFormIsExplained(string field, string value, string expected)
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        Dictionary<string, string> details = OrganizerBrowser.CreateDetails();
        details[field] = value;

        string page = await organizer.CheckEventAsync(details);

        Assert.Contains("Error: Create event", page);
        Assert.Matches($"class=\"validation-message\"[^>]*>[^<]*{expected}", page);
    }

    [Fact]
    public async Task ACookieAndACheckPageWorkOnAnotherCopyOfTheApp()
    {
        await using WebApplicationFactory<Program> otherCopy = app.WithWebHostBuilder(_ => { });
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        string checkPage = await organizer.CheckEventAsync(OrganizerBrowser.CreateDetails());

        string storedKeys = (string)(await app.RunSqlAsync(
            "SELECT string_agg(friendly_name, ',') FROM web.data_protection_keys"))!;

        HttpResponseMessage response = await organizer.MoveTo(otherCopy).SubmitCheckPageAsync(checkPage);

        Assert.EndsWith("/published", response.Headers.Location?.ToString());

        // On one computer, the copies could also share keys through the user's profile. In Azure they cannot.
        Assert.All(
            otherCopy.Services.GetRequiredService<IKeyManager>().GetAllKeys(),
            key => Assert.Contains(key.KeyId.ToString(), storedKeys));
    }
}