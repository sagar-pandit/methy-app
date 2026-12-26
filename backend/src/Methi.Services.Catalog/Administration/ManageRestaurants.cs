using System.ComponentModel.DataAnnotations;
using Methi.Messaging.Store;
using Methi.Services.Catalog.Cities;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Editing;
using Methi.Services.Catalog.Publishing;
using Methi.Services.Catalog.Restaurants;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Administration;

public record NewRestaurant(
    [property: Required, StringLength(100)] string? Name,
    [property: Required, StringLength(50)] string? Cuisine,
    [property: Required, StringLength(200)] string? AddressLine,
    [property: Required, RegularExpression(ManageRestaurants.PincodePattern)] string? Pincode,
    [property: Required] Guid? CityId);

public record RestaurantChange(
    [property: NotBlank, StringLength(100)] string? Name,
    [property: NotBlank, StringLength(50)] string? Cuisine,
    [property: NotBlank, StringLength(200)] string? AddressLine,
    [property: NotBlank, RegularExpression(ManageRestaurants.PincodePattern)] string? Pincode,
    Guid? CityId,
    bool? IsActive)
{
    public bool IsEmpty =>
        this is { Name: null, Cuisine: null, AddressLine: null, Pincode: null, CityId: null, IsActive: null };
}

public record ManagedRestaurantSummary(
    Guid Id, string Name, string Cuisine, Guid CityId, string City, bool IsActive);

public record ManagedRestaurantPage(
    IReadOnlyList<ManagedRestaurantSummary> Items, int Page, int PageSize, int TotalCount);

/// <summary><c>/api/v1/admin/restaurants</c>: listing, adding, changing, opening and closing restaurants.</summary>
public static class ManageRestaurants
{
    public const string PincodePattern = "[1-9][0-9]{5}";
    private const string Taken = "The city already has a restaurant with this name and address.";

    public static async Task<ManagedRestaurantPage> ListAsync(
        CatalogDbContext database,
        CancellationToken cancellationToken,
        Guid? cityId = null,
        bool? isActive = null,
        [Range(1, 10_000)] int page = 1,
        [Range(1, 50)] int pageSize = 20)
    {
        var restaurants = database.Restaurants.AsNoTracking()
            .Where(row => cityId == null || row.CityId == cityId)
            .Where(row => isActive == null || row.IsActive == isActive);
        var totalCount = await restaurants.CountAsync(cancellationToken);
        var rows = await restaurants
            .OrderBy(row => row.Name)
            .ThenBy(row => row.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new ManagedRestaurantPage(
            [.. rows.Select(row => new ManagedRestaurantSummary(
                row.Id, row.Name, row.Cuisine, row.CityId, row.City.Name, row.IsActive))],
            page,
            pageSize,
            totalCount);
    }

    public static async Task<Results<Ok<ManagedRestaurant>, ProblemHttpResult>> GetAsync(
        Guid restaurantId, CatalogDbContext database, Editor editor, CancellationToken cancellationToken) =>
        await editor.ViewAsync(database, restaurantId, cancellationToken) is { } restaurant
            ? TypedResults.Ok(restaurant)
            : Refusals.NotFound();

    /// <summary>A new restaurant is inactive: it has no hours and no menu yet.</summary>
    public static async Task<Results<Created<ManagedRestaurant>, ValidationProblem, ProblemHttpResult>> AddAsync(
        NewRestaurant request, CatalogDbContext database, Editor editor, CancellationToken cancellationToken)
    {
        if (await FindCityAsync(database, request.CityId!.Value, cancellationToken) is not { } city)
        {
            return UnknownCity();
        }

        var restaurant = new Restaurant
        {
            Id = Guid.CreateVersion7(),
            Name = request.Name!.Trim(),
            Cuisine = request.Cuisine!.Trim(),
            AddressLine = request.AddressLine!.Trim(),
            Pincode = request.Pincode!,
            City = city,
        };
        database.Add(restaurant);
        database.AddToOutbox(restaurant.ToChanged());
        var result = await database.SaveAsync(cancellationToken);
        if (result != SaveResult.Saved)
        {
            return Conflicts.For(result, Taken);
        }

        editor.Record("restaurant-added", restaurant.Id);
        return TypedResults.Created((string?)null, restaurant.ToManaged());
    }

    public static async Task<Results<Ok<ManagedRestaurant>, ValidationProblem, ProblemHttpResult>> ChangeAsync(
        Guid restaurantId,
        RestaurantChange change,
        CatalogDbContext database,
        Editor editor,
        CancellationToken cancellationToken)
    {
        if (change.IsEmpty)
        {
            return Refusals.NothingToChange();
        }

        var restaurant = await FindAsync(database, restaurantId, cancellationToken);
        if (restaurant is null)
        {
            return Refusals.NotFound();
        }

        var city = await FindCityAsync(database, change.CityId ?? restaurant.CityId, cancellationToken);
        if (city is null)
        {
            return UnknownCity();
        }

        var (wasActive, oldCityId) = (restaurant.IsActive, restaurant.CityId);
        Apply(change, city, restaurant);
        // A change that alters nothing is neither saved nor published.
        if (!database.ChangeTracker.HasChanges())
        {
            return TypedResults.Ok(restaurant.ToManaged());
        }

        if (WhyNotActive(restaurant, wasActive) is { } reason)
        {
            return Conflicts.Because(reason);
        }

        if (restaurant.IsActive && (!wasActive || oldCityId != city.Id))
        {
            KeepCityActive(database, city);
        }

        restaurant.Version++;
        database.AddToOutbox(restaurant.ToChanged());
        var result = await database.SaveAsync(cancellationToken);
        if (result != SaveResult.Saved)
        {
            return Conflicts.For(result, Taken);
        }

        editor.Record(Describe(wasActive, restaurant.IsActive), restaurant.Id);
        return TypedResults.Ok(restaurant.ToManaged());
    }

    private static void Apply(RestaurantChange change, City city, Restaurant restaurant)
    {
        restaurant.Name = change.Name?.Trim() ?? restaurant.Name;
        restaurant.Cuisine = change.Cuisine?.Trim() ?? restaurant.Cuisine;
        restaurant.AddressLine = change.AddressLine?.Trim() ?? restaurant.AddressLine;
        restaurant.Pincode = change.Pincode ?? restaurant.Pincode;
        restaurant.IsActive = change.IsActive ?? restaurant.IsActive;
        (restaurant.CityId, restaurant.City) = (city.Id, city);
    }

    // Hours and dishes are needed to open. An open restaurant may lose them, and shows as closed or empty.
    private static string? WhyNotActive(Restaurant restaurant, bool wasActive)
    {
        if (!restaurant.IsActive)
        {
            return null;
        }

        if (!restaurant.City.IsActive)
        {
            return "An active restaurant needs an active city.";
        }

        var hasDish = restaurant.MenuSections.Any(section => section.Items.Count > 0);
        return (wasActive, restaurant.OpeningPeriods.Count > 0, hasDish) switch
        {
            (true, _, _) or (_, true, true) => null,
            (_, false, true) => "The restaurant needs opening hours before it can be active.",
            (_, true, false) => "The restaurant needs a dish on its menu before it can be active.",
            _ => "The restaurant needs opening hours and a dish on its menu before it can be active.",
        };
    }

    // Writes the city's row without changing it. If someone deactivates the city at the same moment, the row
    // version lets only one of the two through (research.md R5 of spec 007).
    private static void KeepCityActive(CatalogDbContext database, City city) =>
        database.Entry(city).Property(row => row.IsActive).IsModified = true;

    private static string Describe(bool wasActive, bool isActive) => (wasActive, isActive) switch
    {
        (false, true) => "restaurant-activated",
        (true, false) => "restaurant-deactivated",
        _ => "restaurant-changed",
    };

    private static Task<Restaurant?> FindAsync(
        CatalogDbContext database, Guid restaurantId, CancellationToken cancellationToken) =>
        database.Restaurants
            .Include(row => row.OpeningPeriods)
            .Include(row => row.MenuSections)
            .ThenInclude(section => section.Items.Where(item => item.IsActive))
            .AsSplitQuery()
            .SingleOrDefaultAsync(row => row.Id == restaurantId, cancellationToken);

    private static Task<City?> FindCityAsync(
        CatalogDbContext database, Guid cityId, CancellationToken cancellationToken) =>
        database.Cities.SingleOrDefaultAsync(city => city.Id == cityId, cancellationToken);

    private static ValidationProblem UnknownCity() => Refusals.Field("cityId", "There is no such city.");
}
