using System.Net;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Seatly.Events;

namespace Seatly.Tests;

[Collection(SeatlyAppCollection.Name)]
public class SignInTests(SeatlyApp app)
{
    private const string Refused = "You are not signed in.";

    [Fact]
    public async Task FiveWrongPasswordsLockTheAccount()
    {
        string email = await OrganizerBrowser.CreateUserAsync(app);
        OrganizerBrowser browser = new(app);
        for (int attempt = 0; attempt < 5; attempt++)
        {
            await AssertRefusedAsync(browser, email, "wrong password");
        }

        await AssertRefusedAsync(browser, email, OrganizerBrowser.Password);

        await OrganizerBrowser.CreateUserAsync(app, email: email);
        await browser.SignInAsync(email);
    }

    [Fact]
    public async Task AnUnknownEmailGetsTheSameAnswerAsAWrongPassword()
    {
        await AssertRefusedAsync(new(app), "nobody@example.com", OrganizerBrowser.Password);
    }

    [Fact]
    public async Task ANewPasswordEndsTheSessions()
    {
        string email = await OrganizerBrowser.CreateUserAsync(app);
        OrganizerBrowser browser = new(app);
        await browser.SignInAsync(email);

        await OrganizerBrowser.CreateUserAsync(app, email: email, password: "another long password");

        (await browser.OpenNewEventAsync()).AssertRedirectsTo("/organizer/sign-in");
        await AssertRefusedAsync(browser, email, OrganizerBrowser.Password);
        await browser.SignInAsync(email, "another long password");
    }

    [Fact]
    public async Task ANewRoleReplacesTheOldOne()
    {
        string email = await OrganizerBrowser.CreateUserAsync(app, UserRole.Admin);

        await OrganizerBrowser.CreateUserAsync(app, UserRole.Organizer, email);

        Assert.Equal("Organizer", await app.RunSqlAsync(
            """
            SELECT string_agg(r.name, ',') FROM events.users u
            JOIN events.user_roles ur ON ur.user_id = u.id JOIN events.roles r ON r.id = ur.role_id
            WHERE u.email = $1
            """,
            email));
    }

    [Theory]
    [InlineData(11)]
    [InlineData(129)]
    public async Task APasswordOfTheWrongLengthChangesNothing(int length)
    {
        string email = await OrganizerBrowser.CreateUserAsync(app);
        await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
        {
            Assert.NotEmpty(await scope.ServiceProvider.GetRequiredService<UserAccounts>().SetAsync(
                email, new string('a', length), UserRole.Admin, TestContext.Current.CancellationToken));
        }

        await new OrganizerBrowser(app).SignInAsync(email);
    }

    [Fact]
    public async Task SigningOutEndsTheSession()
    {
        OrganizerBrowser browser = await OrganizerBrowser.SignInAsNewUserAsync(app);

        (await PostAsync(browser, "/organizer/sign-out")).AssertRedirectsTo("/");

        (await browser.OpenNewEventAsync()).AssertRedirectsTo("/organizer/sign-in");
    }

    [Theory]
    [InlineData("/organizer/sign-in")]
    [InlineData("/organizer/sign-out")]
    [InlineData("/organizer/events/new")]
    public async Task AFormOnAnotherSiteIsRefused(string path)
    {
        OrganizerBrowser browser = await OrganizerBrowser.SignInAsNewUserAsync(app);

        // Browsers add this header, and a page cannot change it.
        browser.Client.DefaultRequestHeaders.Add("Sec-Fetch-Site", "cross-site");
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(browser, path)).StatusCode);

        browser.Client.DefaultRequestHeaders.Remove("Sec-Fetch-Site");
        Assert.Equal(HttpStatusCode.OK, (await browser.OpenNewEventAsync()).StatusCode);
    }

    [Fact]
    public async Task ASessionEndsAfterEightHoursEvenWhenItIsUsed()
    {
        MovableClock clock = new();
        await using WebApplicationFactory<Program> appWithClock = app.WithWebHostBuilder(
            builder => builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<CookieAuthenticationOptions>(
                    IdentityConstants.ApplicationScheme, options => options.TimeProvider = clock);
                services.PostConfigure<SecurityStampValidatorOptions>(options => options.TimeProvider = clock);
            }));
        OrganizerBrowser browser = new(appWithClock);
        await browser.SignInAsync(await OrganizerBrowser.CreateUserAsync(app));

        clock.Offset = TimeSpan.FromHours(7.9);
        Assert.Equal(HttpStatusCode.OK, (await browser.OpenNewEventAsync()).StatusCode);

        clock.Offset = TimeSpan.FromHours(8.1);
        (await browser.OpenNewEventAsync()).AssertRedirectsTo("/organizer/sign-in");
    }

    [Fact]
    public async Task ASignedInOrganizerSeesTheErrorPageWhenTheDatabaseFails()
    {
        await using WebApplicationFactory<Program> production =
            app.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        OrganizerBrowser browser = new(production);
        await browser.SignInAsync(await OrganizerBrowser.CreateUserAsync(app));

        await app.RunSqlAsync("ALTER TABLE events.users RENAME TO users_away");
        try
        {
            string page = await (await browser.OpenNewEventAsync()).ReadPageAsync(HttpStatusCode.InternalServerError);
            Assert.Contains("Something went wrong", page);
        }
        finally
        {
            await app.RunSqlAsync("ALTER TABLE events.users_away RENAME TO users");
        }
    }

    [Fact]
    public async Task ATooLongPasswordIsExplained()
    {
        string page = await (await new OrganizerBrowser(app).TrySignInAsync("a@example.com", new string('a', 129)))
            .ReadPageAsync();

        Assert.Contains("<title>Error: ", page);
        Assert.Contains("The password is too long.", page);
        Assert.Matches("<input id=\"password\"[^>]*aria-invalid=\"true\"", page);
    }

    private static async Task AssertRefusedAsync(OrganizerBrowser browser, string email, string password)
    {
        Assert.Contains(Refused, await (await browser.TrySignInAsync(email, password)).ReadPageAsync());
    }

    private static Task<HttpResponseMessage> PostAsync(OrganizerBrowser browser, string path)
    {
        return browser.Client.PostAsync(
            path, new FormUrlEncodedContent([]), TestContext.Current.CancellationToken);
    }

    private sealed class MovableClock : TimeProvider
    {
        public TimeSpan Offset { get; set; }

        public override DateTimeOffset GetUtcNow()
        {
            return base.GetUtcNow() + Offset;
        }
    }
}