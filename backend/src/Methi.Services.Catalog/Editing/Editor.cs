using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Restaurants;
using Prometheus;

namespace Methi.Services.Catalog.Editing;

/// <summary>
/// Who is making the current request, and which restaurants they may edit. That is none until the routes
/// for administrators or staff say otherwise.
/// </summary>
public class Editor(ILogger<Editor> logger)
{
    private static readonly Counter Changes = Metrics.CreateCounter(
        "methi_catalog_changes_total", "Changes to restaurants and menus.", "change", "role");

    private bool _isAdministrator;
    private Guid? _restaurantId;
    private string _userId = "";

    /// <summary>The restaurant that a staff member works at.</summary>
    public Guid RestaurantId =>
        _restaurantId ?? throw new InvalidOperationException("Only staff have a restaurant of their own.");

    public void ActAsAdministrator(string userId) => (_isAdministrator, _userId) = (true, userId);

    public void ActAsStaff(string userId, Guid restaurantId) => (_restaurantId, _userId) = (restaurantId, userId);

    /// <summary>The restaurants the caller may edit. Every search for something to edit starts here.</summary>
    public IQueryable<Restaurant> Restaurants(CatalogDbContext database)
    {
        var (all, own) = (_isAdministrator, _restaurantId);
        return database.Restaurants.Where(restaurant => all || restaurant.Id == own);
    }

    /// <summary>Records a saved change. Names, prices and addresses are left out.</summary>
    public void Record(string change, Guid id)
    {
        var role = _isAdministrator ? "admin" : "staff";
        Changes.WithLabels(change, role).Inc();
        logger.LogInformation("Catalog change {Change} of {Id} by {Role} {UserId}", change, id, role, _userId);
    }
}
