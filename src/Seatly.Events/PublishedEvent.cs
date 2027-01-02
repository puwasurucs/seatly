using Seatly.Seating;

namespace Seatly.Events;

public sealed record PublishedEvent(
    Guid Id,
    string Name,
    Country Country,
    decimal Price,
    DateTimeOffset OnSaleAt,
    DateTimeOffset StartsAt,
    int Rows,
    int SeatsPerRow,
    SaleStatus Status);