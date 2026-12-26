using Methi.Messaging.Consuming;
using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Services.Ordering.Data;
using Microsoft.Extensions.Options;

namespace Methi.Services.Ordering.Orders;

/// <summary>The money is held, so the order waits for the restaurant.</summary>
public class PaymentAuthorisedHandler(
    OrderingDbContext database, TimeProvider clock, IOptions<OrderingOptions> options)
    : IMessageHandler<PaymentAuthorised>
{
    public async Task<HandleResult> HandleAsync(PaymentAuthorised message, CancellationToken cancellationToken)
    {
        var order = await database.Orders.FindAsync([message.OrderId], cancellationToken);
        if (order is null)
        {
            return HandleResult.Done;
        }

        var now = clock.GetUtcNow();
        if (order.PaymentHeld(now, now + options.Value.RestaurantTimeLimit))
        {
            database.AddToOutbox(new OrderAwaitingRestaurant(order.Id, order.RestaurantId));
            OrderMetrics.Count(order.Status);
        }
        else if (order.Status == OrderStatus.Cancelled)
        {
            // Approved too late: the money must not stay held.
            database.AddToOutbox(new VoidPayment(order.Id));
        }

        return HandleResult.Done;
    }
}
