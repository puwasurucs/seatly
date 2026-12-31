using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;

using Seatly.Events;

namespace Seatly.Web;

internal static class SignOutEndpoint
{
    public static void MapSignOutEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/organizer/sign-out", SignOutAsync).WithMetadata(new RequireAntiforgeryTokenAttribute());
    }

    private static async Task<Results<RedirectHttpResult, BadRequest>> SignOutAsync(
        HttpContext context, UserAccounts accounts)
    {
        // The framework refuses forms from other sites by itself, but only when an endpoint reads the form.
        if (context.Features.Get<IAntiforgeryValidationFeature>() is not { IsValid: true })
        {
            return TypedResults.BadRequest();
        }

        await accounts.SignOutAsync();

        return TypedResults.Redirect("/");
    }
}