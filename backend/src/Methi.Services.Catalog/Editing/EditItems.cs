using System.ComponentModel.DataAnnotations;
using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Publishing;
using Methi.Services.Catalog.Restaurants;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Editing;

public record NewMenuItem(
    [property: Required, StringLength(100)] string? Name,
    [property: StringLength(500)] string? Description,
    [property: Required, Range(0.01, 100_000), TwoDecimals] decimal? Price,
    [property: Required] bool? IsVegetarian,
    bool? IsAvailable,
    [property: Range(0, Refusals.LastPosition)] int? Position);

public record MenuItemChange(
    [property: NotBlank, StringLength(100)] string? Name,
    [property: StringLength(500)] string? Description,
    [property: Range(0.01, 100_000), TwoDecimals] decimal? Price,
    bool? IsVegetarian,
    bool? IsAvailable,
    [property: Range(0, Refusals.LastPosition)] int? Position)
{
    public bool IsEmpty =>
        this is { Name: null, Description: null, Price: null, IsVegetarian: null, IsAvailable: null, Position: null };
}

/// <summary>Adding, changing and removing dishes, for administrators and staff.</summary>
public static class EditItems
{
    private const string Taken = "The section already has a dish with this name.";

    public static async Task<Results<Created<ManagedMenuItem>, ProblemHttpResult>> AddAsync(
        Guid sectionId,
        NewMenuItem request,
        CatalogDbContext database,
        Editor editor,
        CancellationToken cancellationToken)
    {
        var section = await editor.Restaurants(database)
            .SelectMany(row => row.MenuSections)
            .Where(row => row.Id == sectionId)
            .Select(row => new { row.RestaurantId, Last = row.Items.Max(item => (int?)item.SortOrder) ?? 0 })
            .SingleOrDefaultAsync(cancellationToken);
        if (section is null)
        {
            return Refusals.NotFound();
        }

        var item = ToItem(sectionId, request, section.Last + 1);
        database.Add(item);
        database.AddToOutbox(new MenuChanged(section.RestaurantId, [item.ToData()]));
        var result = await database.SaveAsync(cancellationToken);
        if (result != SaveResult.Saved)
        {
            return Conflicts.For(result, Taken);
        }

        editor.Record("dish-added", item.Id);
        return TypedResults.Created((string?)null, item.ToManaged());
    }

    public static async Task<Results<Ok<ManagedMenuItem>, ValidationProblem, ProblemHttpResult>> ChangeAsync(
        Guid itemId,
        MenuItemChange change,
        CatalogDbContext database,
        Editor editor,
        CancellationToken cancellationToken)
    {
        if (change.IsEmpty)
        {
            return Refusals.NothingToChange();
        }

        if (await FindAsync(itemId, database, editor, cancellationToken) is not { Item.IsActive: true } found)
        {
            return Refusals.NotFound();
        }

        Apply(change, found.Item);
        var result = await PublishAsync(found, database, cancellationToken);
        if (result != SaveResult.Saved)
        {
            return Conflicts.For(result, Taken);
        }

        editor.Record("dish-changed", itemId);
        return TypedResults.Ok(found.Item.ToManaged());
    }

    public static async Task<Results<NoContent, ProblemHttpResult>> RemoveAsync(
        Guid itemId, CatalogDbContext database, Editor editor, CancellationToken cancellationToken)
    {
        if (await FindAsync(itemId, database, editor, cancellationToken) is not { } found)
        {
            return Refusals.NotFound();
        }

        if (!found.Item.IsActive)
        {
            return TypedResults.NoContent();
        }

        found.Item.IsActive = false;
        if (await PublishAsync(found, database, cancellationToken) != SaveResult.Saved)
        {
            return Conflicts.ChangedMeanwhile();
        }

        editor.Record("dish-removed", itemId);
        return TypedResults.NoContent();
    }

    private static MenuItem ToItem(Guid sectionId, NewMenuItem request, int next) => new()
    {
        Id = Guid.CreateVersion7(),
        SectionId = sectionId,
        Name = request.Name!.Trim(),
        Description = request.Description?.Trim() ?? "",
        Price = request.Price!.Value,
        IsVegetarian = request.IsVegetarian!.Value,
        IsAvailable = request.IsAvailable ?? true,
        IsActive = true,
        SortOrder = request.Position ?? next,
    };

    private static void Apply(MenuItemChange change, MenuItem item)
    {
        item.Name = change.Name?.Trim() ?? item.Name;
        item.Description = change.Description?.Trim() ?? item.Description;
        item.Price = change.Price ?? item.Price;
        item.IsVegetarian = change.IsVegetarian ?? item.IsVegetarian;
        item.IsAvailable = change.IsAvailable ?? item.IsAvailable;
        item.SortOrder = change.Position ?? item.SortOrder;
    }

    private static Task<FoundItem?> FindAsync(
        Guid itemId, CatalogDbContext database, Editor editor, CancellationToken cancellationToken) =>
        editor.Restaurants(database)
            .SelectMany(restaurant => restaurant.MenuSections)
            .SelectMany(
                section => section.Items.Where(item => item.Id == itemId),
                (section, item) => new FoundItem(section.RestaurantId, item))
            .SingleOrDefaultAsync(cancellationToken);

    private static Task<SaveResult> PublishAsync(
        FoundItem found, CatalogDbContext database, CancellationToken cancellationToken)
    {
        found.Item.Version++;
        database.AddToOutbox(new MenuChanged(found.RestaurantId, [found.Item.ToData()]));
        return database.SaveAsync(cancellationToken);
    }

    private sealed record FoundItem(Guid RestaurantId, MenuItem Item);
}
