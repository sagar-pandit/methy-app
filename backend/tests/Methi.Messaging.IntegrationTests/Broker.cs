using System.Text.Json;
using Methi.Messaging.Contracts;
using Methi.Messaging.Rabbit;
using RabbitMQ.Client;

namespace Methi.Tests;

/// <summary>Stands in for another service on the broker.</summary>
public static class Broker
{
    public static async Task PublishAsync<TMessage>(
        RabbitConnection rabbit, TMessage message, Guid? messageId = null)
        where TMessage : IMessage
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var channel = await rabbit.CreateChannelAsync(cancellationToken);
        var properties = new BasicProperties
        {
            MessageId = (messageId ?? Guid.NewGuid()).ToString(),
            Type = typeof(TMessage).Name,
        };
        await channel.BasicPublishAsync(
            TMessage.Route.Exchange, TMessage.Route.RoutingKey, mandatory: true, properties,
            JsonSerializer.SerializeToUtf8Bytes(message, MessageJson.Options), cancellationToken);
    }

    /// <summary>Takes the next message of a queue, waiting until there is one.</summary>
    public static async Task<TMessage> ReceiveAsync<TMessage>(RabbitConnection rabbit, string queue)
        where TMessage : IMessage
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var channel = await rabbit.CreateChannelAsync(cancellationToken);
        BasicGetResult? found = null;
        await ContainerStack.EventuallyAsync(
            async () => (found = await channel.BasicGetAsync(queue, autoAck: true, cancellationToken)) is not null,
            $"{queue} has a message");
        return JsonSerializer.Deserialize<TMessage>(found!.Body.Span, MessageJson.Options)!;
    }
}
