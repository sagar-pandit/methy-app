namespace Methi.Services.Ordering.StaffOrders;

/// <summary>Ordering's copy of who works where (ADR-005). No name is kept.</summary>
public class StaffCopy
{
    public required string UserId { get; init; }
    public Guid RestaurantId { get; set; }
    public bool IsActive { get; set; }

    /// <summary>Catalog's version of the record that this copy was taken from.</summary>
    public int Version { get; set; }
}
