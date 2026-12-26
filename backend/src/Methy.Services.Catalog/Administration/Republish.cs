using Methy.Services.Catalog.Data;
using Methy.Services.Catalog.Publishing;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Methy.Services.Catalog.Administration;

public record Republished(int Restaurants);

/// <summary><c>POST /api/v1/admin/catalog/republish</c>: announces everything again.</summary>
public static class Republish
{
    public static async Task<Accepted<Republished>> HandleAsync(
        CatalogDbContext database, CancellationToken cancellationToken) =>
        TypedResults.Accepted(
            (string?)null, new Republished(await database.RepublishAsync(cancellationToken)));
}
