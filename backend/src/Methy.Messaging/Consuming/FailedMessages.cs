using Methy.Messaging.Rabbit;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace Methy.Messaging.Consuming;

/// <summary>Moves a message that could not be handled to a retry or dead-letter queue (research.md, R5).</summary>
internal sealed class FailedMessages(string queue, ILogger logger)
{
    private const int Steps = 3;

    public async Task RetryAsync(IChannel channel, Delivery delivery, string reason, CancellationToken cancellationToken)
    {
        var attempts = delivery.Attempts + 1;
        if (attempts > Steps * Topology.AttemptsPerDelay)
        {
            await SetAsideAsync(channel, delivery, reason, cancellationToken);
            return;
        }

        var step = ((attempts - 1) / Topology.AttemptsPerDelay) + 1;
        await SendAsync(
            channel, Topology.RetryQueue(queue, step), delivery, delivery.Properties(attempts, error: null),
            cancellationToken);
        MessagingTelemetry.Consumed.WithLabels(delivery.Type, "retried").Inc();
    }

    public async Task SetAsideAsync(
        IChannel channel, Delivery delivery, string reason, CancellationToken cancellationToken)
    {
        await SendAsync(
            channel, Topology.DeadLetterQueue(queue), delivery, delivery.Properties(delivery.Attempts, reason),
            cancellationToken);
        MessagingTelemetry.Consumed.WithLabels(delivery.Type, "dead-lettered").Inc();
        logger.LogError(
            "Set aside {Type} {MessageId} in {Queue}: {Reason}",
            delivery.Type, delivery.MessageId, Topology.DeadLetterQueue(queue), reason);
    }

    // Through the default exchange, straight to the queue, and confirmed before the original is acked.
    private static async Task SendAsync(
        IChannel channel, string target, Delivery delivery, BasicProperties properties,
        CancellationToken cancellationToken) =>
        await channel.BasicPublishAsync("", target, mandatory: true, properties, delivery.Body, cancellationToken);
}
