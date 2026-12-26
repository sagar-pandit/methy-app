using System.ComponentModel.DataAnnotations;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Restaurants;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Editing;

public record NewMenuSection(
    [property: Required, StringLength(100)] string? Name,
    [property: Range(0, Refusals.LastPosition)] int? Position);

public record MenuSectionChange(
    [property: NotBlank, StringLength(100)] string? Name,
    [property: Range(0, Refusals.LastPosition)] int? Position);

/// <summary>Adding, renaming and moving menu sections, for administrators and staff.</summary>
public static class EditSections
{
    private const string Taken = "The restaurant already has a section with this name.";

    public static async Task<Results<Created<ManagedMenuSection>, ProblemHttpResult>> AddAsync(
        Guid restaurantId,
        NewMenuSection request,
        CatalogDbContext database,
        Editor editor,
        CancellationToken cancellationToken)
    {
        var restaurant = editor.Restaurants(database).Where(row => row.Id == restaurantId);
        if (!await restaurant.AnyAsync(cancellationToken))
        {
            return Refusals.NotFound();
        }

        var last = await restaurant.SelectMany(row => row.MenuSections)
            .MaxAsync(row => (int?)row.SortOrder, cancellationToken) ?? 0;
        var section = new MenuSection
        {
            Id = Guid.CreateVersion7(),
            RestaurantId = restaurantId,
            Name = request.Name!.Trim(),
            SortOrder = request.Position ?? last + 1,
        };
        database.Add(section);
        var result = await database.SaveAsync(cancellationToken);
        if (result != SaveResult.Saved)
        {
            return Conflicts.For(result, Taken);
        }

        editor.Record("section-added", section.Id);
        return TypedResults.Created((string?)null, section.ToManaged());
    }

    public static async Task<Results<Ok<ManagedMenuSection>, ValidationProblem, ProblemHttpResult>> ChangeAsync(
        Guid sectionId,
        MenuSectionChange change,
        CatalogDbContext database,
        Editor editor,
        CancellationToken cancellationToken)
    {
        if (change is { Name: null, Position: null })
        {
            return Refusals.NothingToChange();
        }

        var section = await editor.Restaurants(database)
            .SelectMany(row => row.MenuSections)
            .Include(row => row.Items.Where(item => item.IsActive))
            .SingleOrDefaultAsync(row => row.Id == sectionId, cancellationToken);
        if (section is null)
        {
            return Refusals.NotFound();
        }

        section.Name = change.Name?.Trim() ?? section.Name;
        section.SortOrder = change.Position ?? section.SortOrder;
        var result = await database.SaveAsync(cancellationToken);
        if (result != SaveResult.Saved)
        {
            return Conflicts.For(result, Taken);
        }

        editor.Record("section-changed", section.Id);
        return TypedResults.Ok(section.ToManaged());
    }
}
