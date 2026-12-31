namespace Seatly.Seating.Data;

/// <summary>
/// A seat and its owner. A seat can look held long after its hold expired, so only <see cref="SeatSql.IsFree"/>
/// says whether it is free.
/// </summary>
internal sealed class SeatRecord
{
    public Guid EventId { get; init; }

    public int RowNumber { get; init; }

    public int SeatNumber { get; init; }

    public Guid? HoldId { get; init; }

    public DateTimeOffset? HoldExpiresAt { get; init; }
}