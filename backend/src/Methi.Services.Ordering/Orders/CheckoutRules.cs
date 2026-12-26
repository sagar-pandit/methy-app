using Methi.Services.Ordering.MenuCopy;

namespace Methi.Services.Ordering.Orders;

/// <summary>What the menu copy has to say about a checkout, before anything is ordered.</summary>
public static class CheckoutRules
{
    public static CheckoutResult? Refusal(
        CheckoutRequest request,
        CopiedRestaurant? restaurant,
        IReadOnlyDictionary<Guid, CopiedMenuItem> menu,
        DateTimeOffset now)
    {
        if (restaurant is null)
        {
            return CheckoutResult.Refused("menu-not-ready");
        }

        if (!restaurant.IsActive)
        {
            return CheckoutResult.Refused("restaurant-unavailable");
        }

        if (!restaurant.IsOpen(now))
        {
            return CheckoutResult.Refused("restaurant-closed");
        }

        if (!DeliversTo(restaurant, request.Delivery.City))
        {
            return CheckoutResult.Refused("delivery-city-mismatch") with { City = restaurant.City };
        }

        var unavailable = request.Items
            .Select(item => menu[item.ItemId])
            .Where(copy => !copy.IsActive || !copy.IsAvailable)
            .Select(copy => new ItemReference(copy.Id, copy.Name))
            .ToList();
        if (unavailable.Count > 0)
        {
            return CheckoutResult.Refused("item-unavailable", unavailable);
        }

        var changed = request.Items
            .Where(item => menu[item.ItemId].Price != item.Price)
            .Select(item => new PriceChange(
                item.ItemId, menu[item.ItemId].Name, item.Price, menu[item.ItemId].Price))
            .ToList();
        return changed.Count > 0 ? CheckoutResult.Refused("price-changed", changed) : null;
    }

    private static bool DeliversTo(CopiedRestaurant restaurant, string city) =>
        restaurant.CityAliases.Append(restaurant.City)
            .Contains(city.Trim(), StringComparer.OrdinalIgnoreCase);
}
