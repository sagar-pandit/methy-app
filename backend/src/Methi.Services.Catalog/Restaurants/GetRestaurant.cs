using Methi.Services.Catalog.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Restaurants;

public record RestaurantDetails(
    Guid Id,
    string Name,
    string Cuisine,
    bool IsOpen,
    RestaurantAddress Address,
    IReadOnlyList<OpeningHoursPeriod> OpeningPeriods,
    IReadOnlyList<MenuSectionDetails> MenuSections);

public record RestaurantAddress(string Line, string City, string Pincode);

public record OpeningHoursPeriod(string Day, TimeOnly OpensAt, TimeOnly ClosesAt);

public record MenuSectionDetails(Guid Id, string Name, IReadOnlyList<MenuItemDetails> Items);

public record MenuItemDetails(
    Guid Id, string Name, string Description, decimal Price, bool IsVegetarian, bool IsAvailable);

/// <summary><c>GET /api/v1/restaurants/{restaurantId}</c>: one restaurant with its hours and menu.</summary>
public static class GetRestaurant
{
    public static void MapGetRestaurant(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/v1/restaurants/{restaurantId}", HandleAsync);

    // The id is read as text, so that a malformed one gets a 400 that says why (research.md R4).
    private static async Task<Results<Ok<RestaurantDetails>, ValidationProblem, NotFound>> HandleAsync(
        string restaurantId,
        CatalogDbContext database,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(restaurantId, out var id))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(restaurantId)] = ["The restaurant id is not valid."],
            });
        }

        var restaurant = await FindAsync(database, id, cancellationToken);
        return restaurant is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(ToDetails(restaurant, clock.GetUtcNow()));
    }

    // Inactive items are never shown, and neither is a section that has no active item.
    private static Task<Restaurant?> FindAsync(
        CatalogDbContext database, Guid id, CancellationToken cancellationToken) =>
        database.Restaurants
            .AsNoTracking()
            .Include(restaurant => restaurant.OpeningPeriods)
            .Include(restaurant => restaurant.MenuSections
                .Where(section => section.Items.Any(item => item.IsActive))
                .OrderBy(section => section.SortOrder).ThenBy(section => section.Name))
            .ThenInclude(section => section.Items
                .Where(item => item.IsActive)
                .OrderBy(item => item.SortOrder).ThenBy(item => item.Name))
            .AsSplitQuery()
            .SingleOrDefaultAsync(restaurant => restaurant.Id == id && restaurant.IsActive, cancellationToken);

    private static RestaurantDetails ToDetails(Restaurant restaurant, DateTimeOffset now) => new(
        restaurant.Id,
        restaurant.Name,
        restaurant.Cuisine,
        restaurant.OpeningPeriods.AsQueryable().Any(OpeningHours.AppliesAt(now)),
        new RestaurantAddress(restaurant.AddressLine, restaurant.City.Name, restaurant.Pincode),
        restaurant.OpeningPeriods.ToWeek(),
        [.. restaurant.MenuSections.Select(ToDetails)]);

    private static MenuSectionDetails ToDetails(MenuSection section) => new(
        section.Id,
        section.Name,
        [.. section.Items.Select(item => new MenuItemDetails(
            item.Id, item.Name, item.Description, item.Price, item.IsVegetarian, item.IsAvailable))]);

    /// <summary>The periods in order, Monday first.</summary>
    public static IReadOnlyList<OpeningHoursPeriod> ToWeek(this IEnumerable<OpeningPeriod> periods) =>
        [.. periods
            .OrderBy(period => DaysAfterMonday(period.Day))
            .ThenBy(period => period.OpensAt)
            .Select(period => new OpeningHoursPeriod(period.Day.ToString(), period.OpensAt, period.ClosesAt))];

    private static int DaysAfterMonday(DayOfWeek day) => ((int)day + 6) % 7;
}
