using Methy.Messaging.Contracts;
using Methy.Messaging.Store;
using Methy.Services.Ordering.Baskets;
using Methy.Services.Ordering.Data;
using Microsoft.EntityFrameworkCore;

namespace Methy.Services.Ordering.Orders;

/// <summary>What follows from an order being cancelled, saved together with it.</summary>
public static class Cancellation
{
    public static async Task AfterCancellationAsync(
        this OrderingDbContext database, Order order, DateTimeOffset now, CancellationToken cancellationToken)
    {
        database.AddToOutbox(new OrderCancelled(order.Id, order.RestaurantId, order.CancellationReason!.ToString()!));
        OrderMetrics.Count(order.Status);

        // An unpaid order's items go back, unless the customer has started a new basket.
        if (order.CancellationReason != CancellationReason.RestaurantDidNotRespond
            && !await database.Baskets.AnyAsync(
                basket => basket.CustomerId == order.CustomerId, cancellationToken))
        {
            database.Add(BasketOf(order, now));
        }
    }

    private static Basket BasketOf(Order order, DateTimeOffset now)
    {
        var basket = new Basket { CustomerId = order.CustomerId, RestaurantId = order.RestaurantId };
        foreach (var line in order.Lines)
        {
            basket.Set(line.ItemId, line.Quantity, now);
        }

        return basket;
    }
}
