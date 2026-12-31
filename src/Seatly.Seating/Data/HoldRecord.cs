namespace Seatly.Seating.Data;

internal sealed class HoldRecord
{
    public Guid Id { get; init; }

    public Guid EventId { get; init; }

    public required byte[] SecretHash { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }
}