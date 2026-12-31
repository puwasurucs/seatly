namespace Seatly.Events;

public abstract record OwnedEventResult
{
    private OwnedEventResult()
    {
    }

    public sealed record Found(PublishedEvent Event) : OwnedEventResult;

    public sealed record NotFound : OwnedEventResult;

    public sealed record NotAllowed : OwnedEventResult;
}