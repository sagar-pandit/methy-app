namespace Methi.Services.Catalog.Restaurants;

/// <summary>A named group of items in one restaurant's menu, such as "Starters".</summary>
public class MenuSection
{
    public Guid Id { get; init; }
    public Guid RestaurantId { get; init; }
    public required string Name { get; set; }
    public int SortOrder { get; set; }

    /// <summary>Lets only one of two changes at the same moment through.</summary>
    public byte[] RowVersion { get; init; } = [];

    public List<MenuItem> Items { get; } = [];
}
