using Methy.Services.Ordering.Data;
using Methy.Services.Ordering.MenuCopy;
using Microsoft.EntityFrameworkCore;

namespace Methy.Services.Ordering.Baskets;

public enum BasketChange
{
    Done,
    UnknownItem,
    ItemUnavailable,
    OtherRestaurant,
    BasketFull,
    ChangedMeanwhile,
}

/// <summary>The rules for putting items in a basket and taking them out.</summary>
public class BasketChanges(OrderingDbContext database, TimeProvider clock)
{
    public async Task<BasketChange> SetItemAsync(
        string customerId, Guid itemId, SetBasketItemRequest request, CancellationToken cancellationToken)
    {
        var item = await database.MenuItems.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == itemId && candidate.IsActive, cancellationToken);
        if (item is null)
        {
            return BasketChange.UnknownItem;
        }

        if (!item.IsAvailable || !await IsOfferedAsync(item, cancellationToken))
        {
            return BasketChange.ItemUnavailable;
        }

        var basket = await FindAsync(customerId, cancellationToken)
            ?? database.Add(new Basket { CustomerId = customerId, RestaurantId = item.RestaurantId }).Entity;
        if (basket.RestaurantId != item.RestaurantId)
        {
            if (!request.ReplaceBasket)
            {
                return BasketChange.OtherRestaurant;
            }

            basket.Lines.Clear();
            basket.RestaurantId = item.RestaurantId;
        }

        if (!basket.Fits(itemId, request.Quantity))
        {
            return BasketChange.BasketFull;
        }

        basket.Set(itemId, request.Quantity, clock.GetUtcNow());
        return await SaveAsync(cancellationToken);
    }

    /// <summary>Removing what is not there does nothing. An empty basket is deleted.</summary>
    public async Task RemoveItemAsync(string customerId, Guid itemId, CancellationToken cancellationToken)
    {
        var basket = await FindAsync(customerId, cancellationToken);
        if (basket?.Lines.RemoveAll(line => line.ItemId == itemId) is not > 0)
        {
            return;
        }

        basket.UpdatedAt = clock.GetUtcNow();
        if (basket.Lines.Count == 0)
        {
            database.Remove(basket);
        }

        // If another request got there first, the caller is shown the basket as it now is.
        await SaveAsync(cancellationToken);
    }

    private Task<bool> IsOfferedAsync(CopiedMenuItem item, CancellationToken cancellationToken) =>
        database.Restaurants.AnyAsync(
            restaurant => restaurant.Id == item.RestaurantId && restaurant.IsActive, cancellationToken);

    private Task<Basket?> FindAsync(string customerId, CancellationToken cancellationToken) =>
        database.Baskets
            .Include(basket => basket.Lines)
            .SingleOrDefaultAsync(basket => basket.CustomerId == customerId, cancellationToken);

    // Two requests at once: the row version, or the key of a new basket, lets only one through.
    private async Task<BasketChange> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return BasketChange.Done;
        }
        catch (DbUpdateException)
        {
            return BasketChange.ChangedMeanwhile;
        }
    }
}
