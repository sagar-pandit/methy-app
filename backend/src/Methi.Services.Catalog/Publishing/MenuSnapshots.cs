using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Restaurants;
using Methi.Services.Catalog.Staffing;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Publishing;

/// <summary>Tells whoever keeps a copy what restaurants and menus look like now (research.md, R8).</summary>
public static class MenuSnapshots
{
    /// <summary>Run the service with this argument to republish instead of serving.</summary>
    public const string Argument = "--republish";

    /// <summary>
    /// Queues every restaurant, item and staff link, inactive ones included, so that a copy also learns
    /// what was removed. Returns the numbers of restaurants and links.
    /// </summary>
    public static async Task<(int Restaurants, int Staff)> RepublishAsync(this CatalogDbContext database, CancellationToken cancellationToken)
    {
        var restaurants = await database.Restaurants
            .AsNoTracking()
            .Include(restaurant => restaurant.OpeningPeriods)
            .Include(restaurant => restaurant.MenuSections)
            .ThenInclude(section => section.Items)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        foreach (var restaurant in restaurants)
        {
            database.AddToOutbox(restaurant.ToChanged());
            database.AddToOutbox(new MenuChanged(
                restaurant.Id,
                [.. restaurant.MenuSections.SelectMany(section => section.Items).Select(item => item.ToData())]));
        }

        var staff = await database.Staff.AsNoTracking().ToListAsync(cancellationToken);
        foreach (var person in staff)
        {
            database.AddToOutbox(person.ToChanged());
        }

        await database.SaveChangesAsync(cancellationToken);
        return (restaurants.Count, staff.Count);
    }

    public static StaffChanged ToChanged(this Staff staff) =>
        new(staff.UserId, staff.RestaurantId, staff.Version, staff.IsActive);

    public static RestaurantChanged ToChanged(this Restaurant restaurant) => new(
        restaurant.Id,
        restaurant.Version,
        restaurant.Name,
        restaurant.AddressLine,
        restaurant.City.Name,
        restaurant.Pincode,
        restaurant.IsActive,
        [.. restaurant.OpeningPeriods.Select(period =>
            new OpeningPeriodData(period.Day, period.OpensAt, period.ClosesAt))],
        restaurant.City.AlternativeNames);

    public static MenuItemData ToData(this MenuItem item) =>
        new(item.Id, item.Version, item.Name, item.Price, item.IsAvailable, item.IsActive);
}
