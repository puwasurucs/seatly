using Seatly.Seating;

namespace Seatly.Events.Data;

/// <summary>A published event, which cannot change. A database trigger refuses updates and deletes.</summary>
internal sealed class EventRecord
{
    public Guid Id { get; init; }

    public Guid OrganizerId { get; init; }

    public required string Name { get; init; }

    public Country Country { get; init; }

    public DateTimeOffset StartsAt { get; init; }

    public DateTimeOffset OnSaleAt { get; init; }

    public int RowCount { get; init; }

    public int SeatsPerRow { get; init; }

    public decimal Price { get; init; }

    public DateTimeOffset PublishedAt { get; init; }
}