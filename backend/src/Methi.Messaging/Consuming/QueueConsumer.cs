using System.Diagnostics;
using Methi.Messaging.Rabbit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Methi.Messaging.Consuming;

/// <summary>The queue a service reads and how each message type in it is handled.</summary>
public sealed record ConsumedQueue(string Name, IReadOnlyList<MessageDispatcher> Dispatchers);

/// <summary>Reads a service's queue one message at a time.</summary>
public sealed class QueueConsumer(
    ConsumedQueue queue,
    IServiceScopeFactory scopes,
    RabbitConnection rabbit,
    IOptions<RabbitOptions> options,
    ILogger<QueueConsumer> logger) : BackgroundService
{
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromSeconds(2);

    private readonly FailedMessages _failures = new(queue.Name, logger);
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.IsEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested && !await TryConsumeAsync(stoppingToken))
        {
            await Task.Delay(PauseAfterFailure, stoppingToken);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }
    }

    // Once started, the client resumes consuming by itself after a lost connection.
    private async Task<bool> TryConsumeAsync(CancellationToken stoppingToken)
    {
        try
        {
            _channel = await rabbit.CreateChannelAsync(stoppingToken);
            await _channel.BasicQosAsync(0, 10, global: false, stoppingToken);
            var consumer = new AsyncEventingBasicConsumer(_channel);
            consumer.ReceivedAsync += (_, received) => HandleAsync(
                Delivery.From(received.DeliveryTag, received.BasicProperties, received.Body), stoppingToken);
            await _channel.BasicConsumeAsync(queue.Name, autoAck: false, consumer, stoppingToken);
            return true;
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Could not start reading {Queue}", queue.Name);
            return false;
        }
    }

    private async Task HandleAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        using var activity = MessagingTelemetry.Start(
            $"consume {delivery.Type}", ActivityKind.Consumer, delivery.TraceParent);
        try
        {
            await ProcessAsync(delivery, cancellationToken);
            await _channel!.BasicAckAsync(delivery.Tag, multiple: false, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Not even the retry queue could be reached, so the broker keeps the message.
            logger.LogError(exception, "Returning {Type} {MessageId} to the queue", delivery.Type, delivery.MessageId);
            await Task.Delay(PauseAfterFailure, cancellationToken);
            await _channel!.BasicNackAsync(delivery.Tag, multiple: false, requeue: true, cancellationToken);
        }
    }

    private async Task ProcessAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        var dispatcher = queue.Dispatchers.FirstOrDefault(candidate => candidate.Type == delivery.Type);
        if (dispatcher is null || !Guid.TryParse(delivery.MessageId, out var messageId))
        {
            await _failures.SetAsideAsync(_channel!, delivery, "Unknown type or missing id", cancellationToken);
            return;
        }

        try
        {
            var outcome = await DispatchAsync(dispatcher, messageId, delivery.Body, cancellationToken);
            if (outcome == "early")
            {
                await _failures.RetryAsync(_channel!, delivery, "It arrived early", cancellationToken);
                return;
            }

            MessagingTelemetry.Consumed.WithLabels(delivery.Type, outcome).Inc();
        }
        catch (UnreadableMessageException exception)
        {
            await _failures.SetAsideAsync(_channel!, delivery, exception.Message, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Failed to handle {Type} {MessageId}", delivery.Type, delivery.MessageId);
            await _failures.RetryAsync(_channel!, delivery, exception.GetType().Name, cancellationToken);
        }
    }

    // Losing a race for the same row is normal, so it is tried again at once, with fresh data.
    private async Task<string> DispatchAsync(
        MessageDispatcher dispatcher, Guid messageId, byte[] body, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                return await dispatcher.DispatchAsync(scope.ServiceProvider, messageId, body, cancellationToken);
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                logger.LogDebug("Trying {MessageId} again after a conflicting change", messageId);
            }
        }
    }
}
