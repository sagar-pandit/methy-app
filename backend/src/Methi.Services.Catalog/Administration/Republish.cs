using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Publishing;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Methi.Services.Catalog.Administration;

public record Republished(int Restaurants, int Staff);

/// <summary><c>POST /api/v1/admin/catalog/republish</c>: announces everything again.</summary>
public static class Republish
{
    public static async Task<Accepted<Republished>> HandleAsync(
        CatalogDbContext database, CancellationToken cancellationToken)
    {
        var (restaurants, staff) = await database.RepublishAsync(cancellationToken);
        return TypedResults.Accepted((string?)null, new Republished(restaurants, staff));
    }
}
