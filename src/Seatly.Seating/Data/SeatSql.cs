namespace Seatly.Seating.Data;

/// <summary>The SQL that creates seats and decides who gets one (ADRs 1 and 2).</summary>
internal static class SeatSql
{
    /// <summary>
    /// The only definition of "free", for a seat with the alias s. A seat with an owner but no expiry time is not free.
    /// </summary>
    public const string IsFree = "(s.hold_id IS NULL OR s.hold_expires_at <= now())";

    public const string AddEvent =
        """
        INSERT INTO seating.events (id, name, price, on_sale_at, starts_at, country)
        VALUES ($1, $2, $3, $4, $5, $6)
        """;

    public const string ChangeEvent = "UPDATE seating.events SET name = $2, starts_at = $3 WHERE id = $1";

    /// <summary>One statement for up to 10,000 seats, so that none of them has to be sent from the app.</summary>
    public const string AddSeats =
        """
        INSERT INTO seating.seats (event_id, row_number, seat_number)
        SELECT $1, r, n
        FROM generate_series(1, $2) AS r, generate_series(1, $3) AS n
        """;

    /// <summary>Creates the hold only while the event is on sale.</summary>
    public const string CreateHold =
        """
        INSERT INTO seating.holds (id, event_id, secret_hash, expires_at)
        SELECT $1, e.id, $3, now() + $4
        FROM seating.events AS e
        WHERE e.id = $2 AND e.on_sale_at <= now() AND now() < e.starts_at
        RETURNING expires_at
        """;

    /// <summary>
    /// Claims one seat. The join means that no seat can be claimed when <see cref="CreateHold"/> created nothing.
    /// </summary>
    public const string ClaimSeat =
        $"""
        UPDATE seating.seats AS s
        SET hold_id = h.id, hold_expires_at = h.expires_at
        FROM seating.holds AS h
        WHERE h.id = $1
          AND s.event_id = $2 AND s.row_number = $3 AND s.seat_number = $4
          AND {IsFree}
        """;

    public const string GetSaleOpening =
        """
        SELECT e.on_sale_at, now() < e.on_sale_at
        FROM seating.events AS e
        WHERE e.id = $1
        """;
}