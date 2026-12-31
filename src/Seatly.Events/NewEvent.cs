using Seatly.Seating;

namespace Seatly.Events;

/// <summary>The details of an event that is not published yet. Only the <see cref="EventPublisher"/> can save it.</summary>
/// <param name="Id">
/// Chosen before publishing, so that sending the same details twice publishes one event.
/// </param>
/// <param name="Price">In the currency of the country.</param>
public sealed record NewEvent(
    Guid Id,
    string Name,
    Country Country,
    DateTimeOffset StartsAt,
    DateTimeOffset OnSaleAt,
    int Rows,
    int SeatsPerRow,
    int Price)
{
    public const int MaxNameLength = 100;

    public const int MaxSeats = 10_000;

    public const int MaxPriceInRupees = 1_000_000;

    public const int MaxPriceInKronor = 100_000;

    public int MaxPrice => Country == Country.SriLanka ? MaxPriceInRupees : MaxPriceInKronor;
}