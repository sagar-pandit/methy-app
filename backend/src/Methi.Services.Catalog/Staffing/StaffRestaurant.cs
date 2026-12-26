using System.Security.Claims;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Editing;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Staffing;

/// <summary>
/// <c>/api/v1/staff/restaurant</c>: staff see and change the menu and hours of the restaurant they are
/// linked to. No request names a restaurant.
/// </summary>
public static class StaffRestaurant
{
    /// <summary>The policy and the role have the same name.</summary>
    public const string Policy = "restaurant-staff";

    public static void AddStaffRestaurant(this IServiceCollection services) =>
        services.AddAuthorizationBuilder().AddPolicy(Policy, policy => policy.RequireRole(Policy));

    public static void MapStaffRestaurant(this IEndpointRouteBuilder app)
    {
        var own = app.MapGroup("/api/v1/staff/restaurant").RequireAuthorization(Policy)
            .AddEndpointFilter(RequireLinkAsync);
        own.MapGet("", async Task<Results<Ok<ManagedRestaurant>, ProblemHttpResult>> (
            CatalogDbContext database, Editor editor, CancellationToken cancellationToken) =>
            await editor.ViewAsync(database, editor.RestaurantId, cancellationToken) is { } restaurant
                ? TypedResults.Ok(restaurant)
                : Refusals.NotFound());
        own.MapPut("/opening-hours", (
            OpeningHoursChange change, CatalogDbContext database, Editor editor, CancellationToken cancellationToken) =>
            EditOpeningHours.ReplaceAsync(editor.RestaurantId, change, database, editor, cancellationToken));
        own.MapPost("/menu-sections", (
            NewMenuSection request, CatalogDbContext database, Editor editor, CancellationToken cancellationToken) =>
            EditSections.AddAsync(editor.RestaurantId, request, database, editor, cancellationToken));
        own.MapMenu();
    }

    // The role alone does not say where someone works, or whether they still do.
    private static async ValueTask<object?> RequireLinkAsync(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var database = http.RequestServices.GetRequiredService<CatalogDbContext>();
        var userId = http.User.FindFirstValue("sub");
        var link = await database.Staff.AsNoTracking()
            .SingleOrDefaultAsync(staff => staff.UserId == userId && staff.IsActive, http.RequestAborted);
        if (link is null)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status403Forbidden, title: "You are not staff of a restaurant.");
        }

        http.RequestServices.GetRequiredService<Editor>().ActAsStaff(link.UserId, link.RestaurantId);
        return await next(context);
    }
}
