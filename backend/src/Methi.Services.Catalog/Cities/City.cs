namespace Methi.Services.Catalog.Cities;

/// <summary>A place in India that Methi serves.</summary>
public class City
{
    public Guid Id { get; init; }

    /// <summary>An inactive city is hidden from visitors. It has no active restaurant.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Raised when the city changes, and when a restaurant becomes active in it, so that the two cannot
    /// pass each other.
    /// </summary>
    public byte[] RowVersion { get; init; } = [];

    public List<CityName> Names { get; } = [];

    public string Name => Names.Single(name => name.IsPrimary).Name;

    public IReadOnlyList<string> AlternativeNames =>
        [.. Names.Where(name => !name.IsPrimary).Select(name => name.Name).Order()];
}
