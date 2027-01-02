using System.ComponentModel.DataAnnotations;

using Seatly.Events;

namespace Seatly.Web.Components.Pages.Organizer;

/// <summary>The form as the organizer fills it in. The names match <see cref="EventEdit"/>.</summary>
internal sealed class EditEventInput
{
    [Required(ErrorMessage = "Enter a name.")]
    public string? Name { get; set; }

    /// <summary>Local to the event's country. Missing when the sale has opened, because the form then leaves it out.</summary>
    [Range(typeof(DateTime), "2000-01-01", "9999-12-31", ErrorMessage = "Enter a date after the year 2000.")]
    public DateTime? StartsAt { get; set; }

    public string? LoadedName { get; set; }

    public DateTimeOffset? LoadedStartsAt { get; set; }

    public void CopyFrom(PublishedEvent published)
    {
        Name = published.Name;
        StartsAt = CountryView.For(published.Country).FromUtc(published.StartsAt);
        LoadedName = published.Name;
        LoadedStartsAt = published.StartsAt;
    }
}