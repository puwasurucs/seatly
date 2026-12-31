using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Seatly.Tests;

[Collection(SeatlyAppCollection.Name)]
public class AppTests(SeatlyApp app)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task HomePageIsServed()
    {
        string html = await app.CreateClient().GetStringAsync("/", Cancellation);

        Assert.Contains("<h1>Events</h1>", html);
    }

    [Fact]
    public async Task HealthIsOkWhenTheDatabaseAnswers()
    {
        HttpResponseMessage response = await app.CreateClient().GetAsync("/health", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task HealthFailsWhenTheDatabaseIsDown()
    {
        await using WebApplicationFactory<Program> appWithoutDatabase = app.WithWebHostBuilder(
            builder => builder.UseSetting("ConnectionStrings:Seatly", "Host=127.0.0.1;Port=1;Username=none"));

        HttpResponseMessage response = await appWithoutDatabase.CreateClient().GetAsync("/health", Cancellation);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task VersionNamesTheExactBuild()
    {
        JsonElement version = await app.CreateClient().GetFromJsonAsync<JsonElement>("/version", Cancellation);

        Assert.Matches(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$", version.GetProperty("version").GetString());
        Assert.Matches("^[0-9a-f]{40}$", version.GetProperty("commit").GetString());
    }
}