using System.Net;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Extensions.DependencyInjection;

using Seatly.Events;

namespace Seatly.Tests;

/// <summary>Uses the pages as a browser does: it keeps cookies, and sends a form with the hidden fields it was given.</summary>
internal sealed partial class OrganizerBrowser(WebApplicationFactory<Program> app, CookieContainer? cookies = null)
{
    public const string Password = "correct horse battery";

    private const string SignInPath = "/organizer/sign-in";
    private const string EventsPath = "/organizer/events";
    private const string NewEventPath = "/organizer/events/new";

    private readonly CookieContainer _cookies = cookies ?? new();

    public HttpClient Client => field ??= new HttpClient(
        new CookieContainerHandler(_cookies) { InnerHandler = app.Server.CreateHandler() })
    {
        // The cookie is only sent over HTTPS.
        BaseAddress = new Uri("https://localhost"),
    };

    public static async Task<string> CreateUserAsync(
        SeatlyApp app, UserRole role = UserRole.Organizer, string? email = null, string password = Password)
    {
        email ??= $"{Guid.NewGuid():N}@example.com";
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();

        Assert.Empty(await scope.ServiceProvider.GetRequiredService<UserAccounts>()
            .SetAsync(email, password, role, TestContext.Current.CancellationToken));

        return email;
    }

    public static async Task<OrganizerBrowser> SignInAsNewUserAsync(SeatlyApp app, UserRole role = UserRole.Organizer)
    {
        OrganizerBrowser browser = new(app);
        await browser.SignInAsync(await CreateUserAsync(app, role));

        return browser;
    }

    public static Dictionary<string, string> CreateDetails(string name = "Winter Concert")
    {
        return new()
        {
            ["Input.Name"] = name,
            ["Input.Country"] = "SriLanka",
            ["Input.StartsAt"] = $"{DateTime.UtcNow.Year + 1}-12-12T19:00",
            ["Input.OnSaleAt"] = "2026-01-11T10:00",
            ["Input.Rows"] = "2",
            ["Input.SeatsPerRow"] = "3",
            ["Input.Price"] = "250",
        };
    }

    /// <summary>The copy of this browser's cookies in a browser that talks to another copy of the app.</summary>
    public OrganizerBrowser MoveTo(WebApplicationFactory<Program> otherCopy)
    {
        return new(otherCopy, _cookies);
    }

    public Task<HttpResponseMessage> GetAsync(string path)
    {
        return Client.GetAsync(path, TestContext.Current.CancellationToken);
    }

    public Task<HttpResponseMessage> OpenNewEventAsync()
    {
        return GetAsync(NewEventPath);
    }

    public async Task<HttpResponseMessage> TrySignInAsync(string email, string password = Password)
    {
        string page = await (await GetAsync(SignInPath)).ReadPageAsync();

        return await SubmitAsync(
            page, SignInPath, "sign-in", new() { ["Input.Email"] = email, ["Input.Password"] = password });
    }

    public async Task SignInAsync(string email, string password = Password)
    {
        (await TrySignInAsync(email, password)).AssertRedirectsTo(EventsPath);
    }

    /// <returns>The page that follows: the check page, or the form with its errors.</returns>
    public async Task<string> CheckEventAsync(Dictionary<string, string> details)
    {
        string page = await (await OpenNewEventAsync()).ReadPageAsync();

        return await (await SubmitAsync(page, NewEventPath, "check", details)).ReadPageAsync();
    }

    public Task<HttpResponseMessage> SubmitCheckPageAsync(string checkPage, string form = "publish")
    {
        return SubmitAsync(checkPage, NewEventPath, form, []);
    }

    public async Task<Guid> PublishEventAsync(Dictionary<string, string> details)
    {
        HttpResponseMessage response = await SubmitCheckPageAsync(await CheckEventAsync(details));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return Guid.Parse(PublishedPath().Match(response.Headers.Location!.ToString()).Groups[1].Value);
    }

    public Task<HttpResponseMessage> OpenEditAsync(Guid id)
    {
        return GetAsync($"{EventsPath}/{id}/edit");
    }

    /// <param name="startsAt">Left out when the sale has opened, as the page does.</param>
    public Task<HttpResponseMessage> SubmitEditAsync(string editPage, Guid id, string name, string? startsAt = null)
    {
        Dictionary<string, string> fields = new() { ["Input.Name"] = name };
        if (startsAt is not null)
        {
            fields["Input.StartsAt"] = startsAt;
        }

        return SubmitAsync(editPage, $"{EventsPath}/{id}/edit", "edit", fields);
    }

    private async Task<HttpResponseMessage> SubmitAsync(
        string page, string path, string form, Dictionary<string, string> fields)
    {
        string html = Assert.Single(FormElement().Matches(page), match => match.Value.Contains($"value=\"{form}\"")).Value;
        foreach (Match input in HiddenInput().Matches(html))
        {
            fields[input.Groups[1].Value] = WebUtility.HtmlDecode(input.Groups[2].Value);
        }

        return await Client.PostAsync(path, new FormUrlEncodedContent(fields), TestContext.Current.CancellationToken);
    }

    [GeneratedRegex("<form.*?</form>", RegexOptions.Singleline)]
    private static partial Regex FormElement();

    [GeneratedRegex("<input type=\"hidden\" name=\"([^\"]+)\" value=\"([^\"]*)\"")]
    private static partial Regex HiddenInput();

    [GeneratedRegex("/organizer/events/([0-9a-f-]{36})/published$")]
    private static partial Regex PublishedPath();
}

internal static class PageResponses
{
    public static async Task<string> ReadPageAsync(
        this HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);

        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    public static void AssertRedirectsTo(this HttpResponseMessage response, string path)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(path, new Uri(new Uri("https://localhost"), response.Headers.Location!).AbsolutePath);
    }
}