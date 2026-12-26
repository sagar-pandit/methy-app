using System.Security.Claims;
using Methi.Services.Catalog.Editing;

namespace Methi.Services.Catalog.Administration;

/// <summary><c>/api/v1/admin</c>: what an administrator can manage.</summary>
public static class Admin
{
    /// <summary>The policy and the role have the same name.</summary>
    public const string Policy = "admin";

    public static void AddAdministration(this IServiceCollection services) =>
        services.AddAuthorizationBuilder().AddPolicy(Policy, policy => policy.RequireRole(Policy));

    public static void MapAdministration(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/v1/admin").RequireAuthorization(Policy).AddEndpointFilter(AllowAll);
        admin.MapGet("/restaurants", ManageRestaurants.ListAsync);
        admin.MapPost("/restaurants", ManageRestaurants.AddAsync);
        admin.MapGet("/restaurants/{restaurantId:guid}", ManageRestaurants.GetAsync);
        admin.MapPatch("/restaurants/{restaurantId:guid}", ManageRestaurants.ChangeAsync);
        admin.MapPut("/restaurants/{restaurantId:guid}/opening-hours", EditOpeningHours.ReplaceAsync);
        admin.MapPost("/restaurants/{restaurantId:guid}/menu-sections", EditSections.AddAsync);
        admin.MapMenu();
        admin.MapPost("/catalog/republish", Republish.HandleAsync);
        admin.MapGet("/cities", ManageCities.ListAsync);
        admin.MapPost("/cities", ManageCities.AddAsync);
        admin.MapPatch("/cities/{cityId:guid}", ManageCities.ChangeAsync);
        admin.MapGet("/restaurants/{restaurantId:guid}/staff", ManageStaff.ListAsync);
        admin.MapPost("/restaurants/{restaurantId:guid}/staff", ManageStaff.AddAsync);
        admin.MapDelete("/restaurants/{restaurantId:guid}/staff/{userId}", ManageStaff.RemoveAsync);
    }

    private static ValueTask<object?> AllowAll(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        http.RequestServices.GetRequiredService<Editor>().ActAsAdministrator(http.User.FindFirstValue("sub") ?? "");
        return next(context);
    }
}
