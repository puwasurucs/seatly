namespace Seatly.Seating.Data;

/// <summary>Seating's copy of a published event, which a trigger protects against changes (ADR 8).</summary>
internal sealed class EventRecord
{
    public Guid Id { get; init; }

    public required string Name { get; init; }

    public Country Country { get; init; }

    public decimal Price { get; init; }

    public DateTimeOffset OnSaleAt { get; init; }

    public DateTimeOffset StartsAt { get; init; }
}