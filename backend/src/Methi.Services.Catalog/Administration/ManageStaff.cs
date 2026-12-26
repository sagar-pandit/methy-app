using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Publishing;
using Methi.Services.Catalog.Staffing;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Prometheus;

namespace Methi.Services.Catalog.Administration;

public record NewStaffMember(string? UserId, string? Name);

public record StaffMember(string UserId, string Name);

public record StaffList(IReadOnlyList<StaffMember> Items);

/// <summary><c>/api/v1/admin/restaurants/{restaurantId}/staff</c>: who may handle a restaurant's orders.</summary>
public static class ManageStaff
{
    private static readonly Counter LinkChanges = Metrics.CreateCounter(
        "methi_staff_links_total", "Changes to who works at a restaurant.", "change");

    public static async Task<Results<Ok<StaffList>, ProblemHttpResult>> ListAsync(
        Guid restaurantId, CatalogDbContext database, CancellationToken cancellationToken)
    {
        if (!await database.Restaurants.AnyAsync(row => row.Id == restaurantId, cancellationToken))
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        var staff = await database.Staff
            .Where(row => row.RestaurantId == restaurantId && row.IsActive)
            .OrderBy(row => row.Name)
            .ThenBy(row => row.UserId)
            .Select(row => new StaffMember(row.UserId, row.Name))
            .ToListAsync(cancellationToken);
        return TypedResults.Ok(new StaffList(staff));
    }

    public static async Task<Results<Created<StaffMember>, ValidationProblem, ProblemHttpResult>> AddAsync(
        Guid restaurantId,
        NewStaffMember request,
        CatalogDbContext database,
        ILogger<CatalogDbContext> logger,
        CancellationToken cancellationToken)
    {
        var userId = request.UserId?.Trim() ?? "";
        var name = request.Name?.Trim() ?? "";
        if (Problems(userId, name) is { Count: > 0 } problems)
        {
            return TypedResults.ValidationProblem(problems);
        }

        if (!await database.Restaurants.AnyAsync(
            row => row.Id == restaurantId && row.IsActive, cancellationToken))
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        var staff = await database.Staff.FindAsync([userId], cancellationToken);
        if (staff is { IsActive: true })
        {
            return AlreadyStaff();
        }

        if (staff is null)
        {
            staff = database.Add(new Staff { UserId = userId, Name = name, RestaurantId = restaurantId }).Entity;
        }
        else
        {
            staff.RestaurantId = restaurantId;
            staff.Name = name;
            staff.IsActive = true;
            staff.Version++;
        }

        database.AddToOutbox(staff.ToChanged());
        if (!await TryAddAsync(database, cancellationToken))
        {
            return AlreadyStaff();
        }

        Record(logger, "added", userId, restaurantId);
        return TypedResults.Created((string?)null, new StaffMember(userId, name));
    }

    public static async Task<Results<NoContent, ProblemHttpResult>> RemoveAsync(
        Guid restaurantId,
        string userId,
        CatalogDbContext database,
        ILogger<CatalogDbContext> logger,
        CancellationToken cancellationToken)
    {
        var staff = await database.Staff.SingleOrDefaultAsync(
            row => row.UserId == userId && row.RestaurantId == restaurantId, cancellationToken);
        if (staff is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        if (!staff.IsActive)
        {
            return TypedResults.NoContent();
        }

        staff.IsActive = false;
        staff.Version++;
        database.AddToOutbox(staff.ToChanged());
        if (!await database.TrySaveAsync(cancellationToken))
        {
            return Conflicts.ChangedMeanwhile();
        }

        Record(logger, "removed", userId, restaurantId);
        return TypedResults.NoContent();
    }

    private static Dictionary<string, string[]> Problems(string userId, string name)
    {
        var problems = new Dictionary<string, string[]>();
        if (userId.Length is 0 or > StaffChanged.UserIdMaxLength)
        {
            problems["userId"] = [$"An account id has 1 to {StaffChanged.UserIdMaxLength} characters."];
        }

        if (name.Length is 0 or > Staff.NameMaximumLength)
        {
            problems["name"] = [$"A name has 1 to {Staff.NameMaximumLength} characters."];
        }

        return problems;
    }

    // The key refuses a second record of a person, and the row version a second change of the first.
    private static async Task<bool> TryAddAsync(CatalogDbContext database, CancellationToken cancellationToken)
    {
        try
        {
            return await database.TrySaveAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2627 or 2601 })
        {
            return false;
        }
    }

    // The name is personal data, so it is not logged.
    private static void Record(ILogger logger, string change, string userId, Guid restaurantId)
    {
        LinkChanges.WithLabels(change).Inc();
        logger.LogInformation("Staff {UserId} {Change}, restaurant {RestaurantId}", userId, change, restaurantId);
    }

    private static ProblemHttpResult AlreadyStaff() => TypedResults.Problem(
        statusCode: StatusCodes.Status409Conflict, title: "This person is already staff of a restaurant.");
}
