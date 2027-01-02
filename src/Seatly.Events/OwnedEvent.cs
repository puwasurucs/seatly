namespace Seatly.Events;

/// <param name="OrganizerEmail">Only for an admin, whose list has the events of every organizer.</param>
public sealed record OwnedEvent(PublishedEvent Event, string? OrganizerEmail);