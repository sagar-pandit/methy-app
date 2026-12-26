using Methi.Services.Catalog.Cities;

namespace Methi.Services.Catalog.Restaurants;

/// <summary>A place that sells food.</summary>
public class Restaurant
{
    public Guid Id { get; init; }
    public required string Name { get; set; }
    public required string Cuisine { get; set; }
    public required string AddressLine { get; set; }
    public Guid CityId { get; set; }
    public City City { get; set; } = null!;
    public required string Pincode { get; set; }

    /// <summary>Inactive restaurants are treated as absent.</summary>
    public bool IsActive { get; set; }

    /// <summary>Raised on every change to the details or opening hours.</summary>
    public int Version { get; set; } = 1;

    public List<OpeningPeriod> OpeningPeriods { get; } = [];
    public List<MenuSection> MenuSections { get; } = [];
}
