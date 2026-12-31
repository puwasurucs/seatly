using System.Text.Json;

using Microsoft.AspNetCore.Mvc;

using Seatly.Seating;

namespace Seatly.Web;

internal static class HoldEndpoints
{
    public const string CookieName = "seatly-hold";

    private const int MaxBodyBytes = 4096;

    public static void MapHoldEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/events/{eventId:guid}/holds", HoldAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes));
    }

    private static async Task<IResult> HoldAsync(
        Guid eventId, HttpContext context, SeatHolds seatHolds, CancellationToken cancellationToken)
    {
        if (!context.Request.HasJsonContentType())
        {
            return TypedResults.Problem("Send the seats as JSON.", statusCode: StatusCodes.Status415UnsupportedMediaType);
        }

        HoldRequest? request;
        try
        {
            // Read by hand, because a failed parameter binding would answer with the HTML "not found" page.
            request = await context.Request.ReadFromJsonAsync<HoldRequest>(cancellationToken);
        }
        catch (JsonException)
        {
            return InvalidRequest("The request is not valid JSON.");
        }
        catch (BadHttpRequestException exception)
        {
            return TypedResults.Problem(exception.Message, statusCode: exception.StatusCode);
        }

        HoldResult result = await seatHolds.HoldAsync(eventId, request?.Seats ?? [], cancellationToken);

        return result switch
        {
            HoldResult.Held held => Created(held, context.Response),
            HoldResult.InvalidSelection invalid => InvalidRequest(invalid.Reason),
            HoldResult.EventNotFound => TypedResults.Problem(
                "There is no such event.", statusCode: StatusCodes.Status404NotFound),
            HoldResult.SeatsTaken taken => Refused(
                "seats-taken", "One or more seats are not available, so none are held.", ("seats", taken.Seats)),
            HoldResult.NotOnSaleYet notYet => Refused(
                "not-on-sale-yet", "The sale has not opened yet.", ("onSaleAt", notYet.OnSaleAt)),
            HoldResult.SaleEnded => Refused("sale-ended", "The event has started, so its seats can no longer be held."),
            _ => throw new InvalidOperationException($"Unexpected result {result.GetType()}."),
        };
    }

    private static IResult Created(HoldResult.Held held, HttpResponse response)
    {
        string path = $"/holds/{held.HoldId}";

        // No expiry, because the buyer must still see the result of a payment that came after the hold ended.
        // The path keeps the holds of two tabs apart, so every later step for a hold must be below it.
        response.Cookies.Append(CookieName, held.Secret, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = path,
        });

        return TypedResults.Created(path, new HoldResponse(held.HoldId, held.ExpiresAt));
    }

    private static IResult InvalidRequest(string detail)
    {
        return TypedResults.Problem(detail, statusCode: StatusCodes.Status400BadRequest);
    }

    private static IResult Refused(string code, string detail, params (string Name, object? Value)[] facts)
    {
        Dictionary<string, object?> extensions = new() { ["code"] = code };
        foreach ((string name, object? value) in facts)
        {
            extensions[name] = value;
        }

        return TypedResults.Problem(detail, statusCode: StatusCodes.Status409Conflict, extensions: extensions);
    }

    private sealed record HoldRequest(IReadOnlyList<Seat>? Seats);

    private sealed record HoldResponse(Guid HoldId, DateTimeOffset ExpiresAt);
}