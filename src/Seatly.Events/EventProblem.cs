namespace Seatly.Events;

/// <summary>A reason why an event cannot be published or edited.</summary>
/// <param name="Field">The name of the property of <see cref="NewEvent"/> that has to change.</param>
public sealed record EventProblem(string Field, string Message);