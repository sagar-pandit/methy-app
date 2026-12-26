using Methi.Messaging.Contracts;

namespace Methi.Messaging.Consuming;

public enum HandleResult
{
    Done,

    /// <summary>The message arrived before it could apply. It is kept and tried again.</summary>
    RetryLater,
}

/// <summary>
/// Applies one kind of message. A handler only changes the database context: it never saves, so that
/// its changes, its new outbox rows and the inbox row are saved in one transaction.
/// </summary>
public interface IMessageHandler<in TMessage>
    where TMessage : IMessage
{
    Task<HandleResult> HandleAsync(TMessage message, CancellationToken cancellationToken);
}
