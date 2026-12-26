using System.ComponentModel.DataAnnotations;
using Methy.Messaging.Contracts;
using Methy.Messaging.Store;
using Methy.Services.Catalog.Data;
using Methy.Services.Catalog.Publishing;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methy.Services.Catalog.Administration;

public record MenuItemChange([property: Range(0.01, 100_000)] decimal? Price, bool? IsAvailable);

public record ChangedMenuItem(Guid Id, decimal Price, bool IsAvailable, int Version);

/// <summary><c>PATCH /api/v1/admin/menu-items/{itemId}</c>: a new price or availability.</summary>
public static class ChangeMenuItem
{
    public static async Task<Results<Ok<ChangedMenuItem>, ValidationProblem, ProblemHttpResult>> HandleAsync(
        Guid itemId, MenuItemChange change, CatalogDbContext database, CancellationToken cancellationToken)
    {
        if (Problem(change) is { } problem)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["price"] = [problem] });
        }

        var found = await database.Restaurants
            .SelectMany(restaurant => restaurant.MenuSections)
            .SelectMany(section => section.Items, (section, item) => new { section.RestaurantId, Item = item })
            .SingleOrDefaultAsync(row => row.Item.Id == itemId && row.Item.IsActive, cancellationToken);
        if (found is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        var item = found.Item;
        item.Price = change.Price ?? item.Price;
        item.IsAvailable = change.IsAvailable ?? item.IsAvailable;
        item.Version++;
        database.AddToOutbox(new MenuChanged(found.RestaurantId, [item.ToData()]));
        return await database.TrySaveAsync(cancellationToken)
            ? TypedResults.Ok(new ChangedMenuItem(item.Id, item.Price, item.IsAvailable, item.Version))
            : Conflicts.ChangedMeanwhile();
    }

    private static string? Problem(MenuItemChange change) => change switch
    {
        { Price: null, IsAvailable: null } => "Give a price, an availability or both.",
        // More decimals would be rounded without saying so.
        { Price: { } price } when decimal.Round(price, 2) != price => "A price has at most two decimals.",
        _ => null,
    };
}
