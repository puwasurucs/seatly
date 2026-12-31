using System.ComponentModel.DataAnnotations;

using Seatly.Events;
using Seatly.Seating;

namespace Seatly.Web.Components.Pages.Organizer;

/// <summary>The form as the organizer fills it in. The names match <see cref="NewEvent"/>, and times are local to the country.</summary>
internal sealed class NewEventInput
{
    [Required(ErrorMessage = "Enter a name.")]
    public string? Name { get; set; }

    [Required(ErrorMessage = "Choose a country.")]
    [EnumDataType(typeof(Country), ErrorMessage = "Choose a country.")]
    public Country? Country { get; set; }

    [Required(ErrorMessage = "Enter when the event starts.")]
    [Range(typeof(DateTime), "2000-01-01", "9999-12-31", ErrorMessage = "Enter a date after the year 2000.")]
    public DateTime? StartsAt { get; set; }

    [Required(ErrorMessage = "Enter when the sale opens.")]
    [Range(typeof(DateTime), "2000-01-01", "9999-12-31", ErrorMessage = "Enter a date after the year 2000.")]
    public DateTime? OnSaleAt { get; set; }

    [Required(ErrorMessage = "Enter the number of rows.")]
    public int? Rows { get; set; }

    [Required(ErrorMessage = "Enter the number of seats per row.")]
    public int? SeatsPerRow { get; set; }

    [Required(ErrorMessage = "Enter a price without decimals.")]
    public int? Price { get; set; }

    public void CopyFrom(NewEvent newEvent)
    {
        CountryView country = CountryView.For(newEvent.Country);
        Name = newEvent.Name;
        Country = newEvent.Country;
        StartsAt = country.FromUtc(newEvent.StartsAt);
        OnSaleAt = country.FromUtc(newEvent.OnSaleAt);
        Rows = newEvent.Rows;
        SeatsPerRow = newEvent.SeatsPerRow;
        Price = newEvent.Price;
    }
}