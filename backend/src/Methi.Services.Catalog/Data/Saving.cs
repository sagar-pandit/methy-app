using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Data;

public enum SaveResult
{
    Saved,

    /// <summary>Someone else changed the same record since it was read.</summary>
    ChangedMeanwhile,

    /// <summary>A unique index or key refused the change.</summary>
    Duplicate,
}

/// <summary>Several changes at once: versions and unique indexes let only one through.</summary>
public static class Saving
{
    public static async Task<SaveResult> SaveAsync(
        this CatalogDbContext database, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return SaveResult.Saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            return SaveResult.ChangedMeanwhile;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2627 or 2601 })
        {
            return SaveResult.Duplicate;
        }
    }
}

/// <summary>The answers to a change that was not saved.</summary>
public static class Conflicts
{
    public static ProblemHttpResult ChangedMeanwhile() =>
        Because("Someone else changed this at the same moment. Please try again.");

    public static ProblemHttpResult Because(string title) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: title);

    /// <summary>The answer to a result other than <see cref="SaveResult.Saved"/>.</summary>
    public static ProblemHttpResult For(SaveResult result, string duplicate) =>
        result == SaveResult.Duplicate ? Because(duplicate) : ChangedMeanwhile();
}
