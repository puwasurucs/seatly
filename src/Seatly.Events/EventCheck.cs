namespace Seatly.Events;

/// <param name="Problems">Empty when the event can be published.</param>
public sealed record EventCheck(IReadOnlyList<EventProblem> Problems, bool OpensImmediately);