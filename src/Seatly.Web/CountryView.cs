using System.Globalization;

using Seatly.Seating;

namespace Seatly.Web;

/// <summary>Shows times and prices as people in one country read them. Everywhere else, times are in UTC.</summary>
internal sealed class CountryView
{
    /// <summary>The message for a time that <see cref="ToUtc"/> refuses.</summary>
    public const string ClockChange = "The clocks change at this time. Choose another time.";

    public static readonly CountryView SriLanka = new()
    {
        Country = Country.SriLanka,
        Name = "Sri Lanka",
        TimeName = "Sri Lanka time",
        Currency = "Rs.",
        PriceFormat = "Rs. {0}",
        RupeesPerUnit = 1,
        Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Colombo"),
    };

    public static readonly CountryView Sweden = new()
    {
        Country = Country.Sweden,
        Name = "Sweden",
        TimeName = "Swedish time",
        Currency = "kr",
        PriceFormat = "{0} kr",
        // Fixed on purpose. A real rate changes, so an event's price would too.
        RupeesPerUnit = 30,
        Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Stockholm"),
    };

    public static readonly IReadOnlyList<CountryView> All = [SriLanka, Sweden];

    public required Country Country { get; init; }

    public required string Name { get; init; }

    public required string TimeName { get; init; }

    public required string Currency { get; init; }

    private string PriceFormat { get; init; } = "";

    private decimal RupeesPerUnit { get; init; }

    private TimeZoneInfo Zone { get; init; } = TimeZoneInfo.Utc;

    public static CountryView For(Country country)
    {
        return All.Single(view => view.Country == country);
    }

    /// <returns>
    /// Null when a clock change makes the time impossible: one hour is skipped in spring, and one happens twice in autumn.
    /// </returns>
    public DateTimeOffset? ToUtc(DateTime localTime)
    {
        if (Zone.IsInvalidTime(localTime) || Zone.IsAmbiguousTime(localTime))
        {
            return null;
        }

        return new DateTimeOffset(localTime, Zone.GetUtcOffset(localTime)).ToUniversalTime();
    }

    public DateTime FromUtc(DateTimeOffset time)
    {
        return TimeZoneInfo.ConvertTime(time, Zone).DateTime;
    }

    public string FormatTime(DateTimeOffset time)
    {
        return FromUtc(time).ToString("dddd d MMMM yyyy, HH:mm") + " " + TimeName;
    }

    /// <param name="price">In the currency of <paramref name="priceCountry"/>.</param>
    public string FormatPrice(decimal price, Country priceCountry)
    {
        decimal converted = Math.Round(
            price * For(priceCountry).RupeesPerUnit / RupeesPerUnit, 2, MidpointRounding.AwayFromZero);

        return string.Format(
            CultureInfo.CurrentCulture, PriceFormat, converted.ToString(decimal.IsInteger(converted) ? "N0" : "N2"));
    }
}