namespace Seatly.Events;

/// <summary>The rules that apply both when an event is published and when it is edited.</summary>
internal static class EventRules
{
    public static IEnumerable<EventProblem> FindNameProblems(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > NewEvent.MaxNameLength)
        {
            yield return new(
                nameof(NewEvent.Name), $"Enter a name of at most {NewEvent.MaxNameLength} characters.");
        }
        else if (name.Any(char.IsControl))
        {
            yield return new(nameof(NewEvent.Name), "The name contains a character that cannot be used.");
        }
    }

    public static IEnumerable<EventProblem> FindStartProblems(DateTimeOffset startsAt, DateTimeOffset now)
    {
        if (startsAt <= now)
        {
            yield return new(nameof(NewEvent.StartsAt), "The event must start in the future.");
        }
    }
}