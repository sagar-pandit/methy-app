namespace Methi.Services.Catalog.Restaurants;

/// <summary>Something on the menu, with one price in Indian rupees.</summary>
public class MenuItem
{
    public Guid Id { get; init; }
    public Guid SectionId { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public decimal Price { get; set; }

    /// <summary>Items with egg are not vegetarian.</summary>
    public bool IsVegetarian { get; init; }

    /// <summary>Unavailable items are shown, but are not for sale at the moment.</summary>
    public bool IsAvailable { get; set; }

    /// <summary>Inactive items are removed from the menu and never shown.</summary>
    public bool IsActive { get; init; }

    public int SortOrder { get; init; }

    /// <summary>Raised on every change, so that copies can tell old news from new.</summary>
    public int Version { get; set; } = 1;
}
