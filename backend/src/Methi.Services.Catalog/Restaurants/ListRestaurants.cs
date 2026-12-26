using System.ComponentModel.DataAnnotations;
using Methi.Services.Catalog.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Restaurants;

public record RestaurantSummary(Guid Id, string Name, string Cuisine, bool IsOpen);

public record RestaurantPage(IReadOnlyList<RestaurantSummary> Items, int Page, int PageSize, int TotalCount);

/// <summary>
/// One page of restaurants, open ones first, then by name. <c>v1</c> lists them all, <c>v2</c> those of one
/// city.
/// </summary>
public static class ListRestaurants
{
    public static void MapListRestaurants(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/restaurants", HandleAsync);
        app.MapGet("/api/v2/restaurants", HandleCityAsync);
    }

    private static Task<RestaurantPage> HandleAsync(
        CatalogDbContext database,
        TimeProvider clock,
        CancellationToken cancellationToken,
        [Range(1, 10_000)] int page = 1,
        [Range(1, 50)] int pageSize = 20) =>
        PageAsync(Active(database), clock.GetUtcNow(), page, pageSize, cancellationToken);

    // The id is read as text, so that a missing or malformed one gets a 400 that says why.
    private static async Task<Results<Ok<RestaurantPage>, ValidationProblem, NotFound>> HandleCityAsync(
        CatalogDbContext database,
        TimeProvider clock,
        CancellationToken cancellationToken,
        string? cityId = null,
        [Range(1, 10_000)] int page = 1,
        [Range(1, 50)] int pageSize = 20)
    {
        if (!Guid.TryParse(cityId, out var id))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(cityId)] = ["A valid city id is required."],
            });
        }

        if (!await database.Cities.AnyAsync(city => city.Id == id && city.IsActive, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        var inCity = Active(database).Where(restaurant => restaurant.CityId == id);
        return TypedResults.Ok(await PageAsync(inCity, clock.GetUtcNow(), page, pageSize, cancellationToken));
    }

    private static IQueryable<Restaurant> Active(CatalogDbContext database) =>
        database.Restaurants.AsNoTracking().Where(restaurant => restaurant.IsActive);

    private static async Task<RestaurantPage> PageAsync(
        IQueryable<Restaurant> restaurants,
        DateTimeOffset now,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var totalCount = await restaurants.CountAsync(cancellationToken);
        var items = await ReadPageAsync(restaurants, now, page, pageSize, cancellationToken);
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
