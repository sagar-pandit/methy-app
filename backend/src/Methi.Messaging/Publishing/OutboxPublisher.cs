using System.Diagnostics;
using System.Text;
using Methi.Messaging.Rabbit;
using Methi.Messaging.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Methi.Messaging.Publishing;

/// <summary>Sends the outbox rows of one database to the broker (research.md, R3).</summary>
public sealed class OutboxPublisher<TContext>(
    IServiceScopeFactory scopes,
    RabbitConnection rabbit,
    IOptions<RabbitOptions> options,
    ILogger<OutboxPublisher<TContext>> logger) : BackgroundService
    where TContext : DbContext
{
    private const int BatchSize = 50;
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ConfirmLimit = TimeSpan.FromSeconds(10);

    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.IsEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(await SendBatchAsync(stoppingToken), stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // The rows stay unsent and are tried again.
                logger.LogWarning(exception, "Could not send the outbox");
                await DropChannelAsync();
                await Task.Delay(PauseAfterFailure, stoppingToken);
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await DropChannelAsync();
    }

    private async Task<TimeSpan> SendBatchAsync(CancellationToken cancellationToken)
    {
        // Also declares the topology, before anything is sent.
        _channel ??= await rabbit.CreateChannelAsync(cancellationToken);
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<TContext>();
        return await database.Database.CreateExecutionStrategy().ExecuteAsync(
            async token => await SendLockedRowsAsync(database, token), cancellationToken);
    }

    // The rows stay locked until they are marked, and other copies of the service skip them.
    private async Task<TimeSpan> SendLockedRowsAsync(TContext database, CancellationToken cancellationToken)
    {
        database.ChangeTracker.Clear();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var rows = await database.Set<OutboxMessage>()
            .FromSql($"""
                SELECT TOP ({BatchSize}) * FROM OutboxMessages WITH (UPDLOCK, ROWLOCK, READPAST)
                WHERE SentAt IS NULL ORDER BY Sequence
                """)
            .ToListAsync(cancellationToken);
        var unroutable = 0;
        foreach (var row in rows)
        {
            unroutable += await TrySendAsync(row, cancellationToken) ? 0 : 1;
        }

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return unroutable > 0 ? PauseAfterFailure : rows.Count == BatchSize ? TimeSpan.Zero : Pause;
    }

    private async Task<bool> TrySendAsync(OutboxMessage row, CancellationToken cancellationToken)
    {
        using var activity = MessagingTelemetry.Start($"publish {row.Type}", ActivityKind.Producer, row.TraceParent);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(ConfirmLimit);
        var properties = new BasicProperties
        {
            MessageId = row.MessageId.ToString(),
            Type = row.Type,
            ContentType = "application/json",
            Persistent = true,
            Headers = new Dictionary<string, object?> { ["traceparent"] = activity?.Id ?? row.TraceParent },
        };
        try
        {
            // Mandatory: the broker returns the message if no queue takes it.
            await _channel!.BasicPublishAsync(
                row.Exchange, row.RoutingKey, mandatory: true, properties,
                Encoding.UTF8.GetBytes(row.Payload), limit.Token);
        }
        catch (PublishException exception)
        {
            MessagingTelemetry.Unroutable.WithLabels(row.Type).Inc();
            logger.LogError(exception, "No queue accepted {Type} {MessageId}", row.Type, row.MessageId);
            return false;
        }

        MarkSent(row);
        return true;
    }

    private static void MarkSent(OutboxMessage row)
    {
        row.SentAt = DateTimeOffset.UtcNow;
        if (row.IsSensitive)
        {
            row.Payload = "";
        }

        MessagingTelemetry.Published.WithLabels(row.Type).Inc();
    }

    private async Task DropChannelAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }
    }
}
