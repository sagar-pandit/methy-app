using Methi.Services.Ordering.Data;
using Methi.Services.Ordering.MenuCopy;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.Baskets;

public record BasketView(
    Guid? RestaurantId,
    string? RestaurantName,
    bool IsOpen,
    IReadOnlyList<BasketItemView> Items,
    decimal Total,
    DeliveryDetails? DeliveryDetails);

/// <summary><c>Status</c> is <c>available</c>, <c>unavailable</c> or <c>removed</c>.</summary>
public record BasketItemView(Guid ItemId, string Name, decimal Price, int Quantity, decimal LineTotal, string Status);

public record DeliveryDetails(string AddressLine, string City, string Pincode, string Phone);

/// <summary>A basket as it is now, priced from the menu copy.</summary>
public static class BasketViews
{
    public static async Task<BasketView> ViewBasketAsync(
        this OrderingDbContext database, string customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var details = await database.DeliveryDetailsAsync(customerId, cancellationToken);
        var basket = await database.Baskets
            .AsNoTracking()
            .Include(candidate => candidate.Lines)
            .SingleOrDefaultAsync(candidate => candidate.CustomerId == customerId, cancellationToken);
        if (basket is null)
        {
            return new BasketView(null, null, false, [], 0, details);
        }

        var restaurant = await database.Restaurants
            .AsNoTracking()
            .Include(candidate => candidate.OpeningPeriods)
            .SingleOrDefaultAsync(candidate => candidate.Id == basket.RestaurantId, cancellationToken);
        var items = await ViewItemsAsync(database, basket, restaurant, cancellationToken);
        return new BasketView(
            basket.RestaurantId,
            restaurant?.Name,
            restaurant is { IsActive: true } && restaurant.IsOpen(now),
            items,
            items.Sum(item => item.LineTotal),
            details);
    }

    private static Task<DeliveryDetails?> DeliveryDetailsAsync(
        this OrderingDbContext database, string customerId, CancellationToken cancellationToken) =>
        database.CustomerDetails
            .Where(details => details.CustomerId == customerId)
            .Select(details => new DeliveryDetails(
                details.AddressLine, details.City, details.Pincode, details.Phone))
            .SingleOrDefaultAsync(cancellationToken);

    private static async Task<List<BasketItemView>> ViewItemsAsync(
        OrderingDbContext database, Basket basket, CopiedRestaurant? restaurant, CancellationToken cancellationToken)
    {
        var ids = basket.Lines.Select(line => line.ItemId).ToList();
        var menu = await database.MenuItems
            .AsNoTracking()
            .Where(item => ids.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        return [.. basket.Lines
            .OrderBy(line => line.AddedAt)
            .ThenBy(line => line.ItemId)
            .Select(line => View(line, menu[line.ItemId], restaurant))];
    }

    private static BasketItemView View(BasketLine line, CopiedMenuItem item, CopiedRestaurant? restaurant)
    {
        var status = !item.IsActive ? "removed"
            : item.IsAvailable && restaurant is { IsActive: true } ? "available"
            : "unavailable";
        return new BasketItemView(
            item.Id, item.Name, item.Price, line.Quantity, item.Price * line.Quantity, status);
    }
}
