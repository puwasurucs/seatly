namespace Seatly.Seating;

/// <summary>A seat within one event. Row 1 is at the front.</summary>
public readonly record struct Seat(int Row, int Number);