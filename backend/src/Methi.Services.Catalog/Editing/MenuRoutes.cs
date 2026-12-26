namespace Methi.Services.Catalog.Editing;

/// <summary>The menu requests that administrators and staff have in common.</summary>
public static class MenuRoutes
{
    /// <summary>The group must have set the <see cref="Editor"/>, or nothing is found.</summary>
    public static void MapMenu(this IEndpointRouteBuilder group)
    {
        group.MapPatch("/menu-sections/{sectionId:guid}", EditSections.ChangeAsync);
        group.MapPost("/menu-sections/{sectionId:guid}/items", EditItems.AddAsync);
        group.MapPatch("/menu-items/{itemId:guid}", EditItems.ChangeAsync);
        group.MapDelete("/menu-items/{itemId:guid}", EditItems.RemoveAsync);
    }
}
