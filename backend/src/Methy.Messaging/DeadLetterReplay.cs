using Methy.Messaging.Consuming;
using Methy.Messaging.Rabbit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace Methy.Messaging;

/// <summary>Moves a service's dead letters back to its queue, once their cause is fixed.</summary>
public static class DeadLetterReplay
{
    /// <summary>Run a service with this argument to replay instead of serving.</summary>
    public const string Argument = "--replay-dead-letters";

    public static async Task<int> ReplayDeadLettersAsync(this IHost app, CancellationToken cancellationToken = default)
    {
        var queue = app.Services.GetRequiredService<ConsumedQueue>().Name;
        await using var channel = await app.Services.GetRequiredService<RabbitConnection>()
            .CreateChannelAsync(cancellationToken);
        var moved = 0;
        while (await channel.BasicGetAsync(Topology.DeadLetterQueue(queue), autoAck: false, cancellationToken)
            is { } letter)
        {
            // A fresh start: the attempts are counted from zero again.
            var delivery = Delivery.From(letter.DeliveryTag, letter.BasicProperties, letter.Body);
            await channel.BasicPublishAsync(
                "", queue, mandatory: true, delivery.Properties(attempts: 0, error: null), delivery.Body,
                cancellationToken);
            await channel.BasicAckAsync(delivery.Tag, multiple: false, cancellationToken);
            moved++;
        }

        app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DeadLetterReplay))
            .LogInformation("Moved {Count} dead letters back to {Queue}", moved, queue);
        return moved;
    }
}
