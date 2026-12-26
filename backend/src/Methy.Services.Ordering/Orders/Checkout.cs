using Methy.Messaging.Contracts;
using Methy.Messaging.Store;
using Methy.Services.Ordering.Baskets;
using Methy.Services.Ordering.Data;
using Methy.Services.Ordering.MenuCopy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Methy.Services.Ordering.Orders;

/// <summary>
/// Turns a basket into an order, once. The order, the command to pay and the emptied basket are saved
/// together.
/// </summary>
public class Checkout(OrderingDbContext database, TimeProvider clock, IOptions<OrderingOptions> options)
{
    public async Task<CheckoutResult> PlaceAsync(
        string customerId, Guid key, CheckoutRequest request, CancellationToken cancellationToken)
    {
        var hash = request.Hash();
        if (await FindByKeyAsync(customerId, key, hash, cancellationToken) is { } placed)
        {
            return placed;
        }

        var result = await PlaceNewAsync(customerId, key, hash, request, cancellationToken);
        // A copy of this request may have placed the order meanwhile, which also empties the basket.
        return result.Order is null
            ? await FindByKeyAsync(customerId, key, hash, cancellationToken) ?? result
            : result;
    }

    private async Task<CheckoutResult> PlaceNewAsync(
        string customerId, Guid key, string hash, CheckoutRequest request, CancellationToken cancellationToken)
    {
        var basket = await database.Baskets
            .Include(candidate => candidate.Lines)
            .SingleOrDefaultAsync(candidate => candidate.CustomerId == customerId, cancellationToken);
        if (basket is null)
        {
            return CheckoutResult.Refused("basket-empty");
        }

        if (!Matches(basket, request))
        {
            return CheckoutResult.Refused("basket-changed");
        }

        var restaurant = await database.Restaurants
            .Include(candidate => candidate.OpeningPeriods)
            .SingleOrDefaultAsync(candidate => candidate.Id == basket.RestaurantId, cancellationToken);
        var menu = await ReadMenuAsync(basket, cancellationToken);
        if (CheckoutRules.Refusal(request, restaurant, menu, clock.GetUtcNow()) is { } refusal)
        {
            return refusal;
        }

        var order = NewOrder(customerId, key, hash, request, restaurant!, menu);
        Add(order, request);
        database.Remove(basket);
        await RememberAsync(customerId, request.Delivery, cancellationToken);
        return await SaveAsync(order, cancellationToken);
    }

    private async Task<CheckoutResult?> FindByKeyAsync(
        string customerId, Guid key, string hash, CancellationToken cancellationToken)
    {
        var order = await database.Orders.AsNoTracking().SingleOrDefaultAsync(
            candidate => candidate.CustomerId == customerId && candidate.IdempotencyKey == key, cancellationToken);
        return order is null ? null
            : order.RequestHash == hash ? CheckoutResult.Accepted(order)
            : CheckoutResult.Refused("key-reused");
    }

    private static bool Matches(Basket basket, CheckoutRequest request) =>
        basket.RestaurantId == request.RestaurantId
        && basket.Lines.Count == request.Items.Count
        && basket.Lines.All(line => request.Items.Any(
            item => item.ItemId == line.ItemId && item.Quantity == line.Quantity));

    private Task<Dictionary<Guid, CopiedMenuItem>> ReadMenuAsync(Basket basket, CancellationToken cancellationToken)
    {
        var ids = basket.Lines.Select(line => line.ItemId).ToList();
        return database.MenuItems
            .Where(item => ids.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
    }

    // Names and prices are copied, so that the order never changes with the menu.
    private Order NewOrder(
        string customerId, Guid key, string hash, CheckoutRequest request,
        CopiedRestaurant restaurant, Dictionary<Guid, CopiedMenuItem> menu)
    {
        var now = clock.GetUtcNow();
        var order = new Order
        {
            Id = Guid.CreateVersion7(),
            CustomerId = customerId,
            RestaurantId = restaurant.Id,
            RestaurantName = restaurant.Name,
            Total = request.Items.Sum(item => menu[item.ItemId].Price * item.Quantity),
            AddressLine = request.Delivery.AddressLine,
            City = request.Delivery.City,
            Pincode = request.Delivery.Pincode,
            Phone = request.Delivery.Phone,
            PlacedAt = now,
            DeadlineAt = now + options.Value.PaymentTimeLimit,
            IdempotencyKey = key,
            RequestHash = hash,
        };
        order.Lines.AddRange(request.Items.Select(item => new OrderLine
        {
            OrderId = order.Id,
            ItemId = item.ItemId,
            Name = menu[item.ItemId].Name,
            UnitPrice = menu[item.ItemId].Price,
            Quantity = item.Quantity,
        }));
        return order;
    }

    private void Add(Order order, CheckoutRequest request)
    {
        database.Add(order);
        database.AddToOutbox(new AuthorisePayment(
            order.Id, order.Total, request.PaymentToken, order.DeadlineAt!.Value));
        OrderMetrics.Count(order.Status);
    }

    private async Task RememberAsync(string customerId, DeliveryRequest delivery, CancellationToken cancellationToken)
    {
        var details = await database.CustomerDetails.FindAsync([customerId], cancellationToken)
            ?? database.Add(new CustomerDetails
            {
                CustomerId = customerId,
                AddressLine = "",
                City = "",
                Pincode = "",
                Phone = "",
            }).Entity;
        details.AddressLine = delivery.AddressLine;
        details.City = delivery.City;
        details.Pincode = delivery.Pincode;
        details.Phone = delivery.Phone;
    }

    // Two requests at once: the unique key, or the basket's row version, lets only one through.
    private async Task<CheckoutResult> SaveAsync(Order order, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return CheckoutResult.Accepted(order);
        }
        catch (DbUpdateException)
        {
            database.ChangeTracker.Clear();
            return CheckoutResult.Refused("basket-changed");
        }
    }
}
