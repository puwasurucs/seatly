using System.Net;

namespace Seatly.Tests;

/// <summary>An event keeps its own country, and every visitor sees it in theirs.</summary>
[Collection(SeatlyAppCollection.Name)]
public class CountryTests(SeatlyApp app)
{
    private static int NextYear => DateTime.UtcNow.Year + 1;

    // Sweden is 4 hours and 30 minutes behind Sri Lanka in winter, and 3 hours and 30 minutes in summer.
    [Theory]
    [InlineData("12-12", "13 December", "01:30")]
    [InlineData("07-10", "11 July", "00:30")]
    public async Task AVisitorSeesASwedishEventInTheChosenCountry(string day, string sriLankanDay, string sriLankanTime)
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        Guid id = await organizer.PublishEventAsync(CreateDetails("Sweden", $"{NextYear}-{day}T21:00", "250"));
        OrganizerBrowser visitor = new(app);
        string expected = $"{sriLankanDay} {NextYear}, {sriLankanTime} Sri Lanka time. Rs. 7,500 per seat.";

        string page = await (await visitor.GetAsync($"/events/{id}")).ReadPageAsync();
        Assert.Contains(expected, page);
        Assert.Contains("21:00 Swedish time", page);

        await ChooseAsync(visitor, "SriLanka");
        Assert.Contains(expected, await (await visitor.GetAsync($"/events/{id}")).ReadPageAsync());

        await ChooseAsync(visitor, "Sweden");
        page = await (await visitor.GetAsync($"/events/{id}")).ReadPageAsync();
        Assert.Contains($"{NextYear}, 21:00 Swedish time. 250 kr per seat.", page);
        Assert.DoesNotContain("Sri Lanka time", page);

        string list = await (await visitor.GetAsync("/")).ReadPageAsync();
        Assert.Contains($"{NextYear}, 21:00 Swedish time", list);
        Assert.Contains("250 kr per seat.", list);
        Assert.DoesNotContain("Sri Lanka time", list);
    }

    [Fact]
    public async Task TheCountryOfTheEventDecidesWhatTheOrganizerTyped()
    {
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);
        await ChooseAsync(organizer, "Sweden");
        Assert.Matches("value=\"Sweden\" selected", await (await organizer.OpenNewEventAsync()).ReadPageAsync());
        Dictionary<string, string> details = CreateDetails("SriLanka", $"{NextYear}-12-12T21:00", "1000");

        string checkPage = await organizer.CheckEventAsync(details);
        Assert.Contains("21:00 Sri Lanka time", checkPage);
        Assert.Contains("16:30 Swedish time", checkPage);
        Assert.Contains("Rs. 1,000 or 33.33 kr", checkPage);

        Guid id = await organizer.PublishEventAsync(details);
        foreach (string schema in new[] { "events", "seating" })
        {
            Assert.Equal("SriLanka 1000 15:30", await app.RunSqlAsync(
                $"""
                SELECT country || ' ' || price::int || ' ' || to_char(starts_at AT TIME ZONE 'UTC', 'HH24:MI')
                FROM {schema}.events WHERE id = $1
                """,
                id));
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(10)]
    public async Task ATimeDuringAClockChangeIsRefusedInSwedenOnly(int month)
    {
        // The clocks change on the last Sunday of March and October. 02:30 is skipped, or happens twice.
        DateTime day = new(NextYear, month, 31);
        string time = $"{day.AddDays(-(int)day.DayOfWeek):yyyy-MM-dd}T02:30";
        OrganizerBrowser organizer = await OrganizerBrowser.SignInAsNewUserAsync(app);

        Assert.Contains(
            "The clocks change at this time.", await organizer.CheckEventAsync(CreateDetails("Sweden", time, "250")));
        Assert.Contains(
            "02:30 Sri Lanka time", await organizer.CheckEventAsync(CreateDetails("SriLanka", time, "250")));
    }

    [Theory]
    [InlineData("/events/1", "/events/1")]
    [InlineData("https://example.com/", "/")]
    [InlineData("//example.com/", "/")]
    public async Task ChoosingACountryNeverLeavesTheSite(string returnUrl, string expected)
    {
        HttpResponseMessage response = await PostAsync(new(app), "Sweden", returnUrl);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(expected, response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task AnUnknownCountryIsRefused()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(new(app), "Atlantis", "/")).StatusCode);
    }

    private static Dictionary<string, string> CreateDetails(string country, string startsAt, string price)
    {
        Dictionary<string, string> details = OrganizerBrowser.CreateDetails();
        details["Input.Country"] = country;
        details["Input.StartsAt"] = startsAt;
        details["Input.Price"] = price;

        return details;
    }

    private static async Task ChooseAsync(OrganizerBrowser browser, string country)
    {
        (await PostAsync(browser, country, "/")).AssertRedirectsTo("/");
    }

    private static Task<HttpResponseMessage> PostAsync(OrganizerBrowser browser, string country, string returnUrl)
    {
        return browser.Client.PostAsync(
            "/country",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["country"] = country, ["returnUrl"] = returnUrl }),
            TestContext.Current.CancellationToken);
    }
}