using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Restaurants;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Editing;

/// <summary>A restaurant as those who manage it see it: also when inactive, and with empty sections.</summary>
public record ManagedRestaurant(
    Guid Id,
    string Name,
    string Cuisine,
    string AddressLine,
    string Pincode,
    Guid CityId,
    string City,
    bool IsActive,
    IReadOnlyList<OpeningHoursPeriod> OpeningPeriods,
    IReadOnlyList<ManagedMenuSection> MenuSections);

public record ManagedMenuSection(Guid Id, string Name, int Position, IReadOnlyList<ManagedMenuItem> Items);

public record ManagedMenuItem(
    Guid Id,
    string Name,
    string Description,
    decimal Price,
    bool IsVegetarian,
    bool IsAvailable,
    int Position,
    int Version);

public static class ManagedViews
{
    /// <summary>The restaurant, or null if the caller may not see it. Removed dishes are left out.</summary>
    public static async Task<ManagedRestaurant?> ViewAsync(
        this Editor editor, CatalogDbContext database, Guid restaurantId, CancellationToken cancellationToken)
    {
        var restaurant = await editor.Restaurants(database)
            .AsNoTracking()
            .Include(row => row.OpeningPeriods)
            .Include(row => row.MenuSections)
            .ThenInclude(section => section.Items.Where(item => item.IsActive))
            .AsSplitQuery()
            .SingleOrDefaultAsync(row => row.Id == restaurantId, cancellationToken);
        return restaurant?.ToManaged();
    }

    public static ManagedRestaurant ToManaged(this Restaurant restaurant) => new(
        restaurant.Id,
        restaurant.Name,
        restaurant.Cuisine,
        restaurant.AddressLine,
        restaurant.Pincode,
        restaurant.City.Id,
        restaurant.City.Name,
        restaurant.IsActive,
        restaurant.OpeningPeriods.ToWeek(),
        [.. restaurant.MenuSections
            .OrderBy(section => section.SortOrder).ThenBy(section => section.Name)
            .Select(ToManaged)]);

    public static ManagedMenuSection ToManaged(this MenuSection section) => new(
        section.Id,
        section.Name,
        section.SortOrder,
        [.. section.Items.OrderBy(item => item.SortOrder).ThenBy(item => item.Name).Select(ToManaged)]);

    public static ManagedMenuItem ToManaged(this MenuItem item) => new(
        item.Id,
        item.Name,
        item.Description,
        item.Price,
        item.IsVegetarian,
        item.IsAvailable,
        item.SortOrder,
        item.Version);
}
