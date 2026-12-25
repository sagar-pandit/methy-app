using System.Text.Json;
using Methy.Messaging.Contracts;
using Methy.Messaging.Rabbit;
using RabbitMQ.Client;

namespace Methy.Tests;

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
}
