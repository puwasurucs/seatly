using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Seatly.Seating;

namespace Seatly.Web;

/// <summary>The country that a visitor chose, kept in a cookie. It only changes what the pages show.</summary>
internal static class CountryChoice
{
    private const string CookieName = "seatly-country";

    /// <returns>Sri Lanka until the visitor chooses, because most of them are there.</returns>
    public static CountryView GetCountry(this HttpContext context)
    {
        string? value = context.Request.Cookies[CookieName];

        return CountryView.All.SingleOrDefault(view => view.Country.ToString() == value) ?? CountryView.SriLanka;
    }

    public static void MapCountryEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/country", Choose);
    }

    private static Results<RedirectHttpResult, BadRequest> Choose(
        HttpContext context, [FromForm] string country, [FromForm] string returnUrl)
    {
        if (!CountryView.All.Any(view => view.Country.ToString() == country))
        {
            return TypedResults.BadRequest();
        }

        context.Response.Cookies.Append(CookieName, country, new CookieOptions
        {
            HttpOnly = true,
            MaxAge = TimeSpan.FromDays(365),
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
        });

        // Otherwise a link to Seatly could send visitors on to another site.
        return TypedResults.Redirect(RedirectHttpResult.IsLocalUrl(returnUrl) ? returnUrl : "/");
    }
}