using Methi.Messaging.Consuming;
using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Services.Ordering.Data;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.Orders;

/// <summary>The money is taken, so preparation starts.</summary>
public class PaymentCapturedHandler(OrderingDbContext database, ILogger<PaymentCapturedHandler> logger)
    : IMessageHandler<PaymentCaptured>
{
    public async Task<HandleResult> HandleAsync(PaymentCaptured message, CancellationToken cancellationToken)
    {
        var order = await database.Orders.FindAsync([message.OrderId], cancellationToken);
        if (order?.Captured() == true)
        {
            database.AddToOutbox(new OrderConfirmed(order.Id, order.RestaurantId));
            OrderMetrics.Count(order.Status);
        }
        else if (order?.Status == OrderStatus.Cancelled)
        {
            // Should not happen. The money needs a refund, which a person has to give for now.
            logger.LogError("Order {OrderId} was cancelled but its money was taken", message.OrderId);
        }

        return HandleResult.Done;
    }
}

/// <summary>The money cannot be taken, so the order is cancelled and the hold released.</summary>
public class CaptureFailedHandler(OrderingDbContext database, TimeProvider clock)
    : IMessageHandler<CaptureFailed>
{
    public async Task<HandleResult> HandleAsync(CaptureFailed message, CancellationToken cancellationToken)
    {
        var order = await database.Orders
            .Include(candidate => candidate.Lines)
            .SingleOrDefaultAsync(candidate => candidate.Id == message.OrderId, cancellationToken);
        if (order?.CaptureFailed() == true)
        {
            database.AddToOutbox(new VoidPayment(order.Id));
            await database.AfterCancellationAsync(order, clock.GetUtcNow(), cancellationToken);
        }

        return HandleResult.Done;
    }
}
