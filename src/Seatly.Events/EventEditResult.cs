namespace Seatly.Events;

/// <summary>Only <see cref="Saved"/> means that the change was made.</summary>
public abstract record EventEditResult
{
    private EventEditResult()
    {
    }

    public sealed record Saved : EventEditResult;

    public sealed record NotFound : EventEditResult;

    public sealed record NotAllowed : EventEditResult;

    /// <summary>Someone else changed the event after the editor opened it.</summary>
    public sealed record ChangedByOthers : EventEditResult;

    /// <summary>The start time can no longer change, but the name can.</summary>
    public sealed record SaleHasOpened : EventEditResult;

    public sealed record EventHasStarted : EventEditResult;

    public sealed record Invalid(IReadOnlyList<EventProblem> Problems) : EventEditResult;
}