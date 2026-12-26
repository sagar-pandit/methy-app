namespace Methi.Messaging.Store;

/// <summary>A message that was saved together with the change it announces, and still has to be sent.</summary>
public class OutboxMessage
{
    /// <summary>The order in which rows were written.</summary>
    public long Sequence { get; init; }

    public Guid MessageId { get; init; }
    public required string Type { get; init; }
    public required string Exchange { get; init; }
    public required string RoutingKey { get; init; }
    public required string Payload { get; set; }
    public bool IsSensitive { get; init; }
    public string? TraceParent { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? SentAt { get; set; }
}
