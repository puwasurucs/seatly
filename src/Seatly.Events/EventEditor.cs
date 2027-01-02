using System.Security.Claims;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Npgsql;

using Seatly.Events.Data;
using Seatly.Seating;

namespace Seatly.Events;

public sealed class EventEditor
{
    private readonly EventsDbContext _context;
    private readonly PublishedEvents _publishedEvents;

    internal EventEditor(EventsDbContext context, PublishedEvents publishedEvents)
    {
        _context = context;
        _publishedEvents = publishedEvents;
    }

    /// <summary>Changes the event and Seating's copy of it, or nothing at all (ADR 13).</summary>
    public async Task<EventEditResult> SaveAsync(
        ClaimsPrincipal user, EventEdit edit, CancellationToken cancellationToken = default)
    {
        await using IDbContextTransaction transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        // Another edit of this event waits here. New holds do not, because their foreign key needs a weaker lock.
        await _context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM events.events WHERE id = {edit.Id} FOR NO KEY UPDATE", cancellationToken);

        OwnedEventResult owned = await _publishedEvents.FindOwnedAsync(user, edit.Id, cancellationToken);
        if (owned is not OwnedEventResult.Found { Event: var current })
        {
            return owned is OwnedEventResult.NotAllowed ? new EventEditResult.NotAllowed() : new EventEditResult.NotFound();
        }

        // Saving twice, as a double click does, must not look like a change by someone else.
        if (edit.Name == current.Name && edit.StartsAt == current.StartsAt)
        {
            return new EventEditResult.Saved();
        }

        // now() would be the time before the wait for the lock, when the sale may not have been open yet.
        DateTimeOffset now = (await _context.Database
            .SqlQuery<DateTimeOffset>($"SELECT clock_timestamp()")
            .ToListAsync(cancellationToken))[0];

        if (FindRefusal(edit, current, now) is { } refusal)
        {
            return refusal;
        }

        await _context.Database.ExecuteSqlAsync(
            $"UPDATE events.events SET name = {edit.Name}, starts_at = {edit.StartsAt} WHERE id = {edit.Id}",
            cancellationToken);
        await EventSeats.ChangeEventAsync(
            (NpgsqlTransaction)transaction.GetDbTransaction(), edit.Id, edit.Name, edit.StartsAt, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new EventEditResult.Saved();
    }

    private static EventEditResult? FindRefusal(EventEdit edit, PublishedEvent current, DateTimeOffset now)
    {
        if (current.StartsAt <= now)
        {
            return new EventEditResult.EventHasStarted();
        }

        if (edit.LoadedName != current.Name || edit.LoadedStartsAt != current.StartsAt)
        {
            return new EventEditResult.ChangedByOthers();
        }

        List<EventProblem> problems = [.. EventRules.FindNameProblems(edit.Name)];
        if (edit.StartsAt != current.StartsAt)
        {
            if (current.OnSaleAt <= now)
            {
                return new EventEditResult.SaleHasOpened();
            }

            problems.AddRange(EventRules.FindStartProblems(edit.StartsAt, now));
            if (problems.Count == 0 && edit.StartsAt <= current.OnSaleAt)
            {
                problems.Add(new(nameof(EventEdit.StartsAt), "The event must start after the sale opens."));
            }
        }

        return problems.Count > 0 ? new EventEditResult.Invalid(problems) : null;
    }
}