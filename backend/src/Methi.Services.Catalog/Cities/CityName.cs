namespace Methi.Services.Catalog.Cities;

/// <summary>A city's name or one of its alternative names. No two cities share one.</summary>
public class CityName
{
    public const int MaximumLength = 100;

    public required string Name { get; init; }
    public Guid CityId { get; init; }

    /// <summary>The name that is shown.</summary>
    public bool IsPrimary { get; init; }
}
