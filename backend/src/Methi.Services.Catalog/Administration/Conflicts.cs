using Methi.Services.Catalog.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Administration;

/// <summary>Two changes at once: the version lets only one through.</summary>
public static class Conflicts
{
    public static async Task<bool> TrySaveAsync(
        this CatalogDbContext database, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public static ProblemHttpResult ChangedMeanwhile() => TypedResults.Problem(
        statusCode: StatusCodes.Status409Conflict,
        title: "Someone else changed this at the same moment. Please try again.");
}
