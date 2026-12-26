namespace Methi.Services.Catalog.Administration;

/// <summary><c>/api/v1/admin</c>: the few changes an administrator can make so far.</summary>
public static class Admin
{
    /// <summary>The policy and the role have the same name.</summary>
    public const string Policy = "admin";

    public static void AddAdministration(this IServiceCollection services) =>
        services.AddAuthorizationBuilder().AddPolicy(Policy, policy => policy.RequireRole(Policy));

    public static void MapAdministration(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/v1/admin").RequireAuthorization(Policy);
        admin.MapPatch("/menu-items/{itemId:guid}", ChangeMenuItem.HandleAsync);
        admin.MapPut("/restaurants/{restaurantId:guid}/opening-hours", ChangeOpeningHours.HandleAsync);
        admin.MapPost("/catalog/republish", Republish.HandleAsync);
        admin.MapGet("/cities", ManageCities.ListAsync);
        admin.MapPost("/cities", ManageCities.AddAsync);
        admin.MapPatch("/cities/{cityId:guid}", ManageCities.ChangeAsync);
        admin.MapGet("/restaurants/{restaurantId:guid}/staff", ManageStaff.ListAsync);
        admin.MapPost("/restaurants/{restaurantId:guid}/staff", ManageStaff.AddAsync);
        admin.MapDelete("/restaurants/{restaurantId:guid}/staff/{userId}", ManageStaff.RemoveAsync);
    }
}
