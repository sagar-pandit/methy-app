using Methy.Messaging.Consuming;
using Methy.Messaging.Contracts;
using Methy.Services.Ordering.Data;
using Microsoft.EntityFrameworkCore;

namespace Methy.Services.Ordering.Orders;

/// <summary>A declined payment cancels the order. No money is held.</summary>
public class PaymentDeclinedHandler(OrderingDbContext database, TimeProvider clock)
    : IMessageHandler<PaymentDeclined>
{
    public async Task<HandleResult> HandleAsync(PaymentDeclined message, CancellationToken cancellationToken)
    {
        var order = await database.Orders
            .Include(candidate => candidate.Lines)
            .SingleOrDefaultAsync(candidate => candidate.Id == message.OrderId, cancellationToken);
        if (order?.Decline() == true)
        {
            await database.AfterCancellationAsync(order, clock.GetUtcNow(), cancellationToken);
        }

        return HandleResult.Done;
    }
}

/// <summary>Payment holds nothing for the order any more.</summary>
public class PaymentVoidedHandler(OrderingDbContext database, TimeProvider clock) : IMessageHandler<PaymentVoided>
{
    public async Task<HandleResult> HandleAsync(PaymentVoided message, CancellationToken cancellationToken)
    {
        var order = await database.Orders.FindAsync([message.OrderId], cancellationToken);
        order?.Released(clock.GetUtcNow());
        return HandleResult.Done;
    }
}
