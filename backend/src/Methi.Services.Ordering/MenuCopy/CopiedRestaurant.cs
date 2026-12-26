namespace Methi.Services.Ordering.MenuCopy;

/// <summary>Ordering's copy of what it needs to know about a restaurant (ADR-005).</summary>
public class CopiedRestaurant
{
    public Guid Id { get; init; }

    /// <summary>Catalog's version of the restaurant that this copy was taken from.</summary>
    public int Version { get; set; }

    public required string Name { get; set; }
    public required string AddressLine { get; set; }
    public required string City { get; set; }
    public required string Pincode { get; set; }

    /// <summary>Other names of the city, which a delivery address may use.</summary>
    public List<string> CityAliases { get; set; } = [];
    public bool IsActive { get; set; }
    public List<CopiedOpeningPeriod> OpeningPeriods { get; } = [];
}

/// <summary>A weekly opening period in India time.</summary>
public class CopiedOpeningPeriod
{
    public int Id { get; init; }
    public Guid RestaurantId { get; init; }
    public DayOfWeek Day { get; init; }
    public TimeOnly OpensAt { get; init; }
    public TimeOnly ClosesAt { get; init; }
}
