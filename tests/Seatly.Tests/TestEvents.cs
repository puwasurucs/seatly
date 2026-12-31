using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Seatly.Seating.Data;

namespace Seatly.Tests;

/// <summary>Creates events directly in Seating's tables, because no module can publish one yet.</summary>
internal static class TestEvents
{
    /// <summary>The times are relative to the database's clock, and the event is on sale by default.</summary>
    public static async Task<Guid> CreateEventAsync(
        this SeatlyApp app, int rows = 1, int seatsPerRow = 4, TimeSpan? opensIn = null, TimeSpan? startsIn = null)
    {
        Guid id = Guid.CreateVersion7();
        TimeSpan opening = opensIn ?? TimeSpan.FromHours(-1);
        TimeSpan start = startsIn ?? TimeSpan.FromHours(1);

        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SeatingDbContext>().Database.ExecuteSqlAsync(
            $"""
            WITH event AS (
                INSERT INTO seating.events (id, name, price, on_sale_at, starts_at)
                VALUES ({id}, 'Test event', 250, now() + {opening}, now() + {start})
                RETURNING id)
            INSERT INTO seating.seats (event_id, row_number, seat_number)
            SELECT event.id, r, n
            FROM event, generate_series(1, {rows}) AS r, generate_series(1, {seatsPerRow}) AS n
            """,
            TestContext.Current.CancellationToken);

        return id;
    }
}