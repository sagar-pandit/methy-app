using Methi.Messaging.Consuming;
using Methi.Messaging.Contracts;
using Methi.Services.Ordering.Data;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.MenuCopy;

/// <summary>Takes over Catalog's names, prices and availability, one item at a time.</summary>
public class MenuChangedHandler(OrderingDbContext database) : IMessageHandler<MenuChanged>
{
    public async Task<HandleResult> HandleAsync(MenuChanged message, CancellationToken cancellationToken)
    {
        var ids = message.Items.Select(item => item.ItemId).ToList();
        var copies = await database.MenuItems
            .Where(item => ids.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        foreach (var item in message.Items)
        {
            if (!copies.TryGetValue(item.ItemId, out var copy))
            {
                copy = new CopiedMenuItem { Id = item.ItemId, RestaurantId = message.RestaurantId, Name = "" };
                database.Add(copy);
            }
            else if (item.Version < copy.Version)
            {
                continue;
            }

            Apply(item, copy);
        }

        return HandleResult.Done;
    }

    private static void Apply(MenuItemData item, CopiedMenuItem copy)
    {
        copy.Version = item.Version;
        copy.Name = item.Name;
        copy.Price = item.Price;
        copy.IsAvailable = item.IsAvailable;
        copy.IsActive = item.IsActive;
    }
}
