using System.ComponentModel.DataAnnotations;
using Methi.Messaging.Store;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Publishing;
using Methi.Services.Catalog.Restaurants;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Editing;

public record OpeningHoursChange(
    [property: Required, MaxLength(28)] IReadOnlyList<NewOpeningPeriod> Periods);

public record NewOpeningPeriod(
    [property: Required, AllowedValues(
        "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday")]
    string Day,
    [property: Required] TimeOnly? OpensAt,
    [property: Required] TimeOnly? ClosesAt);

/// <summary>Replacing the whole week of opening hours, for administrators and staff.</summary>
public static class EditOpeningHours
{
    public static async Task<Results<NoContent, ProblemHttpResult>> ReplaceAsync(
        Guid restaurantId,
        OpeningHoursChange change,
        CatalogDbContext database,
        Editor editor,
        CancellationToken cancellationToken)
    {
        var restaurant = await editor.Restaurants(database)
            .Include(row => row.OpeningPeriods)
            .SingleOrDefaultAsync(row => row.Id == restaurantId, cancellationToken);
        if (restaurant is null)
        {
            return Refusals.NotFound();
        }

        restaurant.OpeningPeriods.Clear();
        restaurant.OpeningPeriods.AddRange(change.Periods.Select(period => new OpeningPeriod
        {
            RestaurantId = restaurant.Id,
            Day = Enum.Parse<DayOfWeek>(period.Day),
            OpensAt = period.OpensAt!.Value,
            ClosesAt = period.ClosesAt!.Value,
        }));
        restaurant.Version++;
        database.AddToOutbox(restaurant.ToChanged());
        if (await database.SaveAsync(cancellationToken) != SaveResult.Saved)
        {
            return Conflicts.ChangedMeanwhile();
        }

        editor.Record("hours-changed", restaurantId);
        return TypedResults.NoContent();
    }
}
