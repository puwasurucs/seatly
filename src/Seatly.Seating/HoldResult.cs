namespace Seatly.Seating;

/// <summary>The outcome of a hold attempt. Every outcome except <see cref="Held"/> leaves nothing behind.</summary>
public abstract record HoldResult
{
    private HoldResult()
    {
    }

    /// <param name="Secret">Proves who made the hold (ADR 7). It is not stored, so this is the only copy.</param>
    public sealed record Held(Guid HoldId, string Secret, DateTimeOffset ExpiresAt) : HoldResult
    {
        // The generated text would put the secret in any log that prints the result.
        public override string ToString()
        {
            return $"Held {{ HoldId = {HoldId}, ExpiresAt = {ExpiresAt:O} }}";
        }
    }

    public sealed record InvalidSelection(string Reason) : HoldResult;

    public sealed record EventNotFound : HoldResult;

    public sealed record NotOnSaleYet(DateTimeOffset OnSaleAt) : HoldResult;

    public sealed record SaleEnded : HoldResult;

    public sealed record SeatsTaken(IReadOnlyList<Seat> Seats) : HoldResult;
}