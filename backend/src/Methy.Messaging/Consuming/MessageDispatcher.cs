using System.Text.Json;
using Methy.Messaging.Contracts;
using Methy.Messaging.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Methy.Messaging.Consuming;

/// <summary>A message that can never be handled, so it is set aside at once.</summary>
public sealed class UnreadableMessageException(string reason) : Exception(reason);

/// <summary>Reads one kind of message and runs its handler behind the inbox (research.md, R4).</summary>
public abstract class MessageDispatcher
{
    public abstract string Type { get; }

    public abstract Task<string> DispatchAsync(
        IServiceProvider services, Guid messageId, ReadOnlyMemory<byte> body, CancellationToken cancellationToken);
}

public sealed class MessageDispatcher<TMessage, TContext> : MessageDispatcher
    where TMessage : IMessage
    where TContext : DbContext
{
    public const string Handled = "handled";
    public const string Duplicate = "duplicate";
    public const string Early = "early";

    public override string Type => typeof(TMessage).Name;

    public override async Task<string> DispatchAsync(
        IServiceProvider services, Guid messageId, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
    {
        var message = Read(body);
        var database = services.GetRequiredService<TContext>();
        if (await database.Set<InboxMessage>().AnyAsync(row => row.MessageId == messageId, cancellationToken))
        {
            return Duplicate;
        }

        var handler = services.GetRequiredService<IMessageHandler<TMessage>>();
        if (await handler.HandleAsync(message, cancellationToken) == HandleResult.RetryLater)
        {
            return Early;
        }

        database.Add(new InboxMessage { MessageId = messageId, ProcessedAt = DateTimeOffset.UtcNow });
        await database.SaveChangesAsync(cancellationToken);
        return Handled;
    }

    // Every message is checked before its handler sees it.
    private static TMessage Read(ReadOnlyMemory<byte> body)
    {
        TMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<TMessage>(body.Span, MessageJson.Options);
        }
        catch (JsonException)
        {
            throw new UnreadableMessageException("The body is not a valid message.");
        }

        var problems = message?.Problems().ToArray() ?? ["The body is empty"];
        return problems.Length == 0
            ? message!
            : throw new UnreadableMessageException(string.Join("; ", problems));
    }
}
