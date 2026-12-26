using Methi.Messaging.Contracts;
using Methi.Messaging.Rabbit;
using Methi.Messaging.Store;
using Methi.Services.Ordering.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Methi.Services.Ordering.Orders;

/// <summary>Cancels the orders whose time is up, and asks for their money to be released.</summary>
public class Deadlines(IServiceScopeFactory scopes, TimeProvider clock, ILogger<Deadlines> logger)
{
    private const int BatchSize = 50;

    public async Task CancelOverdueAsync(CancellationToken cancellationToken)
    {
        foreach (var orderId in await FindOverdueAsync(cancellationToken))
        {
            await CancelAsync(orderId, cancellationToken);
        }
    }

    // For a person to look at: Payment goes on asking the provider meanwhile.
    private async Task RaiseCaptureAlertAsync(
        OrderingDbContext database, Order order, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            OrderMetrics.CaptureOverdue();
            logger.LogError("Taking the money for order {OrderId} is overdue", order.Id);
        }
        catch (DbUpdateException exception)
        {
            logger.LogDebug(exception, "Order {OrderId} changed while being looked at", order.Id);
        }
    }

    private async Task<List<Guid>> FindOverdueAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<OrderingDbContext>();
        var now = clock.GetUtcNow();
        return await database.Orders
            .Where(order => order.Status != OrderStatus.Cancelled && order.DeadlineAt <= now)
            .OrderBy(order => order.DeadlineAt)
            .Select(order => order.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);
    }

    private async Task CancelAsync(Guid orderId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<OrderingDbContext>();
        var order = await database.Orders
            .Include(candidate => candidate.Lines)
            .SingleAsync(candidate => candidate.Id == orderId, cancellationToken);
        var now = clock.GetUtcNow();
        if (order.CaptureOverdue(now))
        {
            await RaiseCaptureAlertAsync(database, order, cancellationToken);
            return;
        }

        if (!order.Expire(now))
        {
            return;
        }

        database.AddToOutbox(new VoidPayment(order.Id));
        await database.AfterCancellationAsync(order, now, cancellationToken);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Cancelled order {OrderId}: {Reason}", order.Id, order.CancellationReason);
        }
        catch (DbUpdateException exception)
        {
            // A payment result or another copy got there first. If still overdue, it is seen again.
            logger.LogDebug(exception, "Order {OrderId} changed while being cancelled", orderId);
        }
    }
}

/// <summary>Looks for overdue orders, again and again.</summary>
public class DeadlineWorker(
    Deadlines deadlines,
    IOptions<OrderingOptions> options,
    IOptions<RabbitOptions> rabbit,
    ILogger<DeadlineWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Without a broker there is nothing to do, as in tests of the web side alone.
        if (!rabbit.Value.IsEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await deadlines.CancelOverdueAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not cancel overdue orders");
            }

            await Task.Delay(options.Value.Poll, stoppingToken);
        }
    }
}
