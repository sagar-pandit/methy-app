using Methi.Services.Catalog.Cities;

namespace Methi.Services.Catalog.Restaurants;

/// <summary>A place that sells food.</summary>
public class Restaurant
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public required string Cuisine { get; init; }
    public required string AddressLine { get; init; }
    public Guid CityId { get; init; }
    public City City { get; init; } = null!;
    public required string Pincode { get; init; }

    /// <summary>Inactive restaurants are treated as absent.</summary>
    public bool IsActive { get; init; }

    /// <summary>Raised on every change to the details or opening hours.</summary>
    public int Version { get; set; } = 1;

    public List<OpeningPeriod> OpeningPeriods { get; } = [];
    public List<MenuSection> MenuSections { get; } = [];
}
