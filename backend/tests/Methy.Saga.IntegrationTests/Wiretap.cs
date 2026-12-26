using Methy.Messaging.Contracts;
using RabbitMQ.Client;

namespace Methy.Saga.IntegrationTests;

/// <summary>Keeps a copy of every message between Ordering and Payment, so that it can be sent again.</summary>
public sealed class Wiretap(IChannel channel, string queue) : IAsyncDisposable
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task<Wiretap> AttachAsync(IChannel channel)
    {
        var queue = (await channel.QueueDeclareAsync(cancellationToken: Cancel)).QueueName;
        await channel.QueueBindAsync(queue, MessageRoute.Events, "#", cancellationToken: Cancel);
        foreach (var command in new[] { AuthorisePayment.Route, VoidPayment.Route })
        {
            await channel.QueueBindAsync(queue, command.Exchange, command.RoutingKey, cancellationToken: Cancel);
        }

        return new Wiretap(channel, queue);
    }

    /// <summary>Sends everything heard so far a second time, with the same ids. Returns how many.</summary>
    public async Task<int> ReplayAsync()
    {
        var count = 0;
        var held = new List<BasicGetResult>();
        while (await channel.BasicGetAsync(queue, autoAck: true, Cancel) is { } message)
        {
            held.Add(message);
        }

        // The copies reach the wiretap too, so it stops listening first.
        await channel.QueueDeleteAsync(queue, cancellationToken: Cancel);
        foreach (var message in held)
        {
            var properties = new BasicProperties
            {
                MessageId = message.BasicProperties.MessageId,
                Type = message.BasicProperties.Type,
            };
            await channel.BasicPublishAsync(
                message.Exchange, message.RoutingKey, mandatory: true, properties, message.Body, Cancel);
            count++;
        }

        return count;
    }

    public ValueTask DisposeAsync() => channel.DisposeAsync();
}
