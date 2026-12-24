using System.ComponentModel.DataAnnotations;
using Methy.Services.Catalog.Data;
using Microsoft.EntityFrameworkCore;

namespace Methy.Services.Catalog.Restaurants;

public record RestaurantSummary(Guid Id, string Name, string Cuisine, bool IsOpen);

public record RestaurantPage(IReadOnlyList<RestaurantSummary> Items, int Page, int PageSize, int TotalCount);

/// <summary><c>GET /api/v1/restaurants</c>: one page of restaurants, open ones first, then by name.</summary>
public static class ListRestaurants
{
    public static void MapListRestaurants(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/v1/restaurants", HandleAsync);

    private static async Task<RestaurantPage> HandleAsync(
        CatalogDbContext database,
        TimeProvider clock,
        CancellationToken cancellationToken,
        [Range(1, 10_000)] int page = 1,
        [Range(1, 50)] int pageSize = 20)
    {
        var active = database.Restaurants.AsNoTracking().Where(restaurant => restaurant.IsActive);
        var totalCount = await active.CountAsync(cancellationToken);
        var items = await ReadPageAsync(active, clock.GetUtcNow(), page, pageSize, cancellationToken);
        return new RestaurantPage(items, page, pageSize, totalCount);
    }

    // The database has to know which restaurants are open, so that it can sort before it cuts a page.
    private static Task<List<RestaurantSummary>> ReadPageAsync(
        IQueryable<Restaurant> restaurants,
        DateTimeOffset now,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var isOpenNow = OpeningHours.AppliesAt(now);
        return restaurants
            .Select(restaurant => new
            {
                restaurant.Id,
                restaurant.Name,
                restaurant.Cuisine,
                IsOpen = restaurant.OpeningPeriods.AsQueryable().Any(isOpenNow),
            })
            .OrderByDescending(restaurant => restaurant.IsOpen)
            .ThenBy(restaurant => restaurant.Name)
            .ThenBy(restaurant => restaurant.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(row => new RestaurantSummary(row.Id, row.Name, row.Cuisine, row.IsOpen))
            .ToListAsync(cancellationToken);
    }
}
