namespace Seatly.Seating;

/// <summary>What Seating keeps about a published event.</summary>
public sealed record EventDetails(
    Guid Id, string Name, Country Country, decimal Price, DateTimeOffset OnSaleAt, DateTimeOffset StartsAt);