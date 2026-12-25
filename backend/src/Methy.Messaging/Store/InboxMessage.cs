namespace Methy.Messaging.Store;

/// <summary>A message that has been handled. It is saved together with what handling it changed.</summary>
public class InboxMessage
{
    public Guid MessageId { get; init; }
    public DateTimeOffset ProcessedAt { get; init; }
}
