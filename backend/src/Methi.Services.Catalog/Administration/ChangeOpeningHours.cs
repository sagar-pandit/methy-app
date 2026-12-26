using System.ComponentModel.DataAnnotations;
using Methi.Messaging.Store;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Publishing;
using Methi.Services.Catalog.Restaurants;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Administration;

public record OpeningHoursChange(
    [property: Required, MaxLength(28)] IReadOnlyList<NewOpeningPeriod> Periods);

public record NewOpeningPeriod(
    [property: Required, AllowedValues(
        "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday")]
    string Day,
    [property: Required] TimeOnly? OpensAt,
    [property: Required] TimeOnly? ClosesAt);

/// <summary><c>PUT /api/v1/admin/restaurants/{restaurantId}/opening-hours</c>: the whole week.</summary>
public static class ChangeOpeningHours
{
    public static async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid restaurantId,
        OpeningHoursChange change,
        CatalogDbContext database,
        CancellationToken cancellationToken)
    {
        var restaurant = await database.Restaurants
            .Include(candidate => candidate.OpeningPeriods)
            .SingleOrDefaultAsync(
                candidate => candidate.Id == restaurantId && candidate.IsActive, cancellationToken);
        if (restaurant is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound);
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
        return await database.TrySaveAsync(cancellationToken)
            ? TypedResults.NoContent()
            : Conflicts.ChangedMeanwhile();
    }
}
