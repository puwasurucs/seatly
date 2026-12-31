using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Npgsql;

using Seatly.Events.Data;
using Seatly.Seating;

namespace Seatly.Events;

public sealed class EventPublisher
{
    private readonly EventsDbContext _context;

    internal EventPublisher(EventsDbContext context)
    {
        _context = context;
    }

    public async Task<EventCheck> CheckAsync(NewEvent newEvent, CancellationToken cancellationToken = default)
    {
        // The database's clock also decides when a sale opens and ends, so the check cannot disagree with it.
        DateTimeOffset now = (await _context.Database
            .SqlQuery<DateTimeOffset>($"SELECT now()")
            .ToListAsync(cancellationToken))[0];

        return new EventCheck([.. FindProblems(newEvent, now)], newEvent.OnSaleAt <= now);
    }

    /// <summary>
    /// Saves the event, its seats and Seating's copy, or nothing at all. Repeating it for the same event is harmless.
    /// </summary>
    /// <returns>The problems that prevented it. Empty when the event is published.</returns>
    public async Task<IReadOnlyList<EventProblem>> PublishAsync(
        Guid organizerId, NewEvent newEvent, CancellationToken cancellationToken = default)
    {
        await using IDbContextTransaction transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        EventCheck check = await CheckAsync(newEvent, cancellationToken);
        if (check.Problems.Count > 0)
        {
            return check.Problems;
        }

        // A second click waits here until the first one is done, and then finds the event.
        int added = await _context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO events.events
                (id, organizer_id, name, country, starts_at, on_sale_at, row_count, seats_per_row, price)
            VALUES
                ({newEvent.Id}, {organizerId}, {newEvent.Name}, {newEvent.Country.ToString()},
                 {newEvent.StartsAt}, {newEvent.OnSaleAt}, {newEvent.Rows}, {newEvent.SeatsPerRow}, {newEvent.Price})
            ON CONFLICT (id) DO NOTHING
            """,
            cancellationToken);

        if (added == 1)
        {
            await EventSeats.AddAsync(
                (NpgsqlTransaction)transaction.GetDbTransaction(),
                new EventDetails(
                    newEvent.Id,
                    newEvent.Name,
                    newEvent.Country,
                    newEvent.Price,
                    newEvent.OnSaleAt,
                    newEvent.StartsAt),
                newEvent.Rows,
                newEvent.SeatsPerRow,
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return [];
    }

    private static IEnumerable<EventProblem> FindProblems(NewEvent newEvent, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(newEvent.Name) || newEvent.Name.Length > NewEvent.MaxNameLength)
        {
            yield return new(
                nameof(NewEvent.Name), $"Enter a name of at most {NewEvent.MaxNameLength} characters.");
        }
        else if (newEvent.Name.Any(char.IsControl))
        {
            yield return new(nameof(NewEvent.Name), "The name contains a character that cannot be used.");
        }

        if (newEvent.StartsAt <= now)
        {
            yield return new(nameof(NewEvent.StartsAt), "The event must start in the future.");
        }

        if (newEvent.OnSaleAt >= newEvent.StartsAt)
        {
            yield return new(nameof(NewEvent.OnSaleAt), "The sale must open before the event starts.");
        }

        if (newEvent.Rows < 1)
        {
            yield return new(nameof(NewEvent.Rows), "Enter at least 1 row.");
        }

        if (newEvent.SeatsPerRow < 1)
        {
            yield return new(nameof(NewEvent.SeatsPerRow), "Enter at least 1 seat per row.");
        }

        // Two large numbers would overflow an int and look like a small event.
        if ((long)newEvent.Rows * newEvent.SeatsPerRow > NewEvent.MaxSeats)
        {
            yield return new(
                nameof(NewEvent.Rows), FormattableString.Invariant($"An event has at most {NewEvent.MaxSeats:N0} seats."));
        }

        if (newEvent.Price < 1 || newEvent.Price > newEvent.MaxPrice)
        {
            yield return new(
                nameof(NewEvent.Price),
                FormattableString.Invariant($"Enter a price from 1 to {newEvent.MaxPrice:N0}."));
        }
    }
}