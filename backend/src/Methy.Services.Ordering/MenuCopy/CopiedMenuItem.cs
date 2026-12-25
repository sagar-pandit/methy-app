namespace Methy.Services.Ordering.MenuCopy;

/// <summary>Ordering's copy of a menu item. Orders are priced from this.</summary>
public class CopiedMenuItem
{
    public Guid Id { get; init; }
    public Guid RestaurantId { get; init; }
    public int Version { get; set; }
    public required string Name { get; set; }
    public decimal Price { get; set; }
    public bool IsAvailable { get; set; }

    /// <summary>Removed items stay, marked inactive.</summary>
    public bool IsActive { get; set; }
}
