using Methi.Services.Catalog.Data;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Cities;

public record CitySummary(Guid Id, string Name);

public record CityList(IReadOnlyList<CitySummary> Items);

/// <summary><c>GET /api/v1/cities</c>: the active cities, by name.</summary>
public static class ListCities
{
    public static void MapListCities(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/v1/cities", HandleAsync);

    private static async Task<CityList> HandleAsync(
        CatalogDbContext database, CancellationToken cancellationToken)
    {
        var cities = await database.Cities
            .AsNoTracking()
            .Where(city => city.IsActive)
            .ToListAsync(cancellationToken);
        return new CityList(
            [.. cities.Select(city => new CitySummary(city.Id, city.Name)).OrderBy(city => city.Name)]);
    }
}
