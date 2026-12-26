namespace Methi.Services.Catalog.Staffing;

/// <summary>A person who works at a restaurant. One record per person, kept when they leave.</summary>
public class Staff
{
    public const int NameMaximumLength = 100;

    /// <summary>The account's <c>sub</c> in Keycloak.</summary>
    public required string UserId { get; init; }

    public Guid RestaurantId { get; set; }
    public required string Name { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>Raised on every change, so that a copy can ignore older news.</summary>
    public int Version { get; set; } = 1;

    public byte[] RowVersion { get; init; } = [];
}
