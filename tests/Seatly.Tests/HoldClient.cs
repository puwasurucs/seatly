using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Seatly.Seating;

namespace Seatly.Tests;

internal static class HoldClient
{
    public static Task<HttpResponseMessage> PostHoldAsync(this HttpClient client, Guid eventId, params Seat[] seats)
    {
        return client.PostAsJsonAsync($"/events/{eventId}/holds", new { seats }, TestContext.Current.CancellationToken);
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);

        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    public static async Task<Guid> ReadHoldIdAsync(this HttpResponseMessage response)
    {
        return (await response.ReadJsonAsync(HttpStatusCode.Created)).GetProperty("holdId").GetGuid();
    }

    public static Seat[] GetSeats(this JsonElement json)
    {
        return json.GetProperty("seats").Deserialize<Seat[]>(JsonSerializerOptions.Web)!;
    }
}