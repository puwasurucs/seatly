namespace Seatly.Seating.Data;

/// <summary>Seating's copy of a published event, in which a trigger lets only the name and start time change (ADRs 8 and 13).</summary>
internal sealed class EventRecord
{
    public Guid Id { get; init; }

    public required string Name { get; init; }

    public Country Country { get; init; }

    public decimal Price { get; init; }

    public DateTimeOffset OnSaleAt { get; init; }

    public DateTimeOffset StartsAt { get; init; }
}