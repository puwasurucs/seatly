namespace Seatly.Events;

/// <summary>A change to a published event. Nothing else about it can change (ADR 13).</summary>
/// <param name="LoadedName">The name when the editor opened the event, which shows whether someone else changed it.</param>
/// <param name="LoadedStartsAt">The start time when the editor opened the event.</param>
public sealed record EventEdit(
    Guid Id, string Name, DateTimeOffset StartsAt, string LoadedName, DateTimeOffset LoadedStartsAt);