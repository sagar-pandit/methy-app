using Methi.Messaging.Consuming;
using Methi.Messaging.Contracts;
using Methi.Services.Ordering.Data;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.MenuCopy;

/// <summary>Takes over Catalog's restaurant details and opening hours.</summary>
public class RestaurantChangedHandler(OrderingDbContext database) : IMessageHandler<RestaurantChanged>
{
    public async Task<HandleResult> HandleAsync(RestaurantChanged message, CancellationToken cancellationToken)
    {
        var copy = await database.Restaurants
            .Include(restaurant => restaurant.OpeningPeriods)
            .SingleOrDefaultAsync(restaurant => restaurant.Id == message.RestaurantId, cancellationToken);
        if (copy is null)
        {
            copy = new CopiedRestaurant
            {
                Id = message.RestaurantId,
                Name = "",
                AddressLine = "",
                City = "",
                Pincode = "",
            };
            database.Add(copy);
        }
        else if (message.Version < copy.Version)
        {
            // Older news than what is already known.
            return HandleResult.Done;
        }

        Apply(message, copy);
        return HandleResult.Done;
    }

    // The same version is applied again, so that a republish repairs a copy that went wrong.
    private static void Apply(RestaurantChanged message, CopiedRestaurant copy)
    {
        copy.Version = message.Version;
        copy.Name = message.Name;
        copy.AddressLine = message.AddressLine;
        copy.City = message.City;
        copy.CityAliases = [.. message.CityAliases ?? []];
        copy.Pincode = message.Pincode;
        copy.IsActive = message.IsActive;
        copy.OpeningPeriods.Clear();
        copy.OpeningPeriods.AddRange(message.OpeningPeriods.Select(period => new CopiedOpeningPeriod
        {
            Day = period.Day,
            OpensAt = period.OpensAt,
            ClosesAt = period.ClosesAt,
        }));
    }
}
