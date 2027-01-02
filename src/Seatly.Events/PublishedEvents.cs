using System.Linq.Expressions;
using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

using Seatly.Events.Data;

namespace Seatly.Events;

public sealed class PublishedEvents
{
    // UtcNow becomes now() in the query, so the database's clock decides.
    private static readonly Expression<Func<EventRecord, PublishedEvent>> ToPublishedEvent = e => new PublishedEvent(
        e.Id,
        e.Name,
        e.Country,
        e.Price,
        e.OnSaleAt,
        e.StartsAt,
        e.RowCount,
        e.SeatsPerRow,
        e.StartsAt <= DateTimeOffset.UtcNow ? SaleStatus.Ended
            : e.OnSaleAt <= DateTimeOffset.UtcNow ? SaleStatus.Open
            : SaleStatus.NotOpenYet);

    private readonly EventsDbContext _context;
    private readonly IAuthorizationService _authorization;

    internal PublishedEvents(EventsDbContext context, IAuthorizationService authorization)
    {
        _context = context;
        _authorization = authorization;
    }

    /// <summary>The events that have not started, soonest first.</summary>
    public async Task<IReadOnlyList<PublishedEvent>> ListUpcomingAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Events
            .Where(e => e.StartsAt > DateTimeOffset.UtcNow)
            .OrderBy(e => e.StartsAt).ThenBy(e => e.Id)
            .Select(ToPublishedEvent)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The events that the user manages: upcoming ones with the soonest first, then started ones with the latest first.
    /// An admin gets everyone's.
    /// </summary>
    public async Task<IReadOnlyList<OwnedEvent>> ListOwnedAsync(
        ClaimsPrincipal user, CancellationToken cancellationToken = default)
    {
        bool isAdmin = user.IsInRole(nameof(UserRole.Admin));
        Guid userId = UserAccounts.GetId(user);

        List<PublishedEvent> events = await _context.Events
            .Where(e => isAdmin || e.OrganizerId == userId)
            .OrderBy(e => e.StartsAt <= DateTimeOffset.UtcNow)
            .ThenBy(e => e.StartsAt <= DateTimeOffset.UtcNow ? null : (DateTimeOffset?)e.StartsAt)
            .ThenByDescending(e => e.StartsAt)
            .ThenBy(e => e.Id)
            .Select(ToPublishedEvent)
            .ToListAsync(cancellationToken);

        if (!isAdmin)
        {
            return [.. events.Select(e => new OwnedEvent(e, null))];
        }

        Dictionary<Guid, string?> emails = await _context.Events
            .Join(_context.Users, e => e.OrganizerId, u => u.Id, (e, u) => new { e.Id, u.Email })
            .ToDictionaryAsync(e => e.Id, e => e.Email, cancellationToken);

        return [.. events.Select(e => new OwnedEvent(e, emails.GetValueOrDefault(e.Id)))];
    }

    public Task<PublishedEvent?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _context.Events
            .Where(e => e.Id == id)
            .Select(ToPublishedEvent)
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Finds an event for someone who manages it. The check is here and not in the page, so that no page can forget it.
    /// </summary>
    public async Task<OwnedEventResult> FindOwnedAsync(
        ClaimsPrincipal user, Guid id, CancellationToken cancellationToken = default)
    {
        EventRecord? record = await _context.Events.AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (record is null)
        {
            return new OwnedEventResult.NotFound();
        }

        AuthorizationResult allowed = await _authorization.AuthorizeAsync(user, record, EventOwnerRequirement.Instance);
        if (!allowed.Succeeded)
        {
            return new OwnedEventResult.NotAllowed();
        }

        return new OwnedEventResult.Found((await FindAsync(id, cancellationToken))!);
    }
}