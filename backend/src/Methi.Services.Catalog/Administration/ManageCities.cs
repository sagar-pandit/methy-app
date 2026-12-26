using Methi.Services.Catalog.Cities;
using Methi.Services.Catalog.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Administration;

public record NewCity(string? Name, IReadOnlyList<string?>? AlternativeNames);

public record CityChange(bool? IsActive);

public record ManagedCity(Guid Id, string Name, IReadOnlyList<string> AlternativeNames, bool IsActive);

public record ManagedCities(IReadOnlyList<ManagedCity> Items);

/// <summary><c>/api/v1/admin/cities</c>: listing, adding and turning cities off and on.</summary>
public static class ManageCities
{
    private const int MaximumAlternativeNames = 5;

    public static async Task<ManagedCities> ListAsync(
        CatalogDbContext database, CancellationToken cancellationToken)
    {
        var cities = await database.Cities.AsNoTracking().ToListAsync(cancellationToken);
        return new ManagedCities([.. cities.Select(ToManaged).OrderBy(city => city.Name)]);
    }

    public static async Task<Results<Created<ManagedCity>, ValidationProblem, ProblemHttpResult>> AddAsync(
        NewCity request, CatalogDbContext database, CancellationToken cancellationToken)
    {
        var names = new[] { request.Name }.Concat(request.AlternativeNames ?? [])
            .Select(name => name?.Trim() ?? "")
            .ToList();
        if (Problem(names) is { } problem)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["name"] = [problem] });
        }

        var city = new City { Id = Guid.CreateVersion7() };
        city.Names.AddRange(names.Select((name, index) =>
            new CityName { Name = name, CityId = city.Id, IsPrimary = index == 0 }));
        database.Add(city);
        return await TryAddAsync(database, cancellationToken)
            ? TypedResults.Created((string?)null, ToManaged(city))
            : TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict, title: "A city already has one of these names.");
    }

    public static async Task<Results<Ok<ManagedCity>, ValidationProblem, ProblemHttpResult>> ChangeAsync(
        Guid cityId, CityChange change, CatalogDbContext database, CancellationToken cancellationToken)
    {
        if (change.IsActive is not { } isActive)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["isActive"] = ["Say whether the city is active."] });
        }

        var city = await database.Cities.SingleOrDefaultAsync(row => row.Id == cityId, cancellationToken);
        if (city is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        if (!isActive && await database.Restaurants.AnyAsync(
            restaurant => restaurant.CityId == cityId && restaurant.IsActive, cancellationToken))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict, title: "The city still has active restaurants.");
        }

        city.IsActive = isActive;
        await database.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ToManaged(city));
    }

    private static string? Problem(List<string> names)
    {
        if (names.Any(name => name.Length is 0 or > CityName.MaximumLength))
        {
            return $"Each name has 1 to {CityName.MaximumLength} characters.";
        }

        if (names.Count > MaximumAlternativeNames + 1)
        {
            return $"A city has at most {MaximumAlternativeNames} alternative names.";
        }

        return names.Distinct(StringComparer.OrdinalIgnoreCase).Count() < names.Count
            ? "A name is given twice."
            : null;
    }

    // The key on the names refuses one that is taken, also when two requests arrive at once.
    private static async Task<bool> TryAddAsync(CatalogDbContext database, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2627 or 2601 })
        {
            return false;
        }
    }

    private static ManagedCity ToManaged(City city) =>
        new(city.Id, city.Name, city.AlternativeNames, city.IsActive);
}
