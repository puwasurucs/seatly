namespace Seatly.Seating;

public sealed class HoldOptions
{
    /// <summary>How long a new hold lasts. Existing holds keep the expiry time they were given (F8).</summary>
    public TimeSpan Duration { get; set; }
}