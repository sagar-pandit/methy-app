namespace Methi.Messaging.Contracts;

/// <summary>A restaurant's details and weekly opening hours, as they are now.</summary>
public sealed record RestaurantChanged(
    Guid RestaurantId,
    int Version,
    string Name,
    string AddressLine,
    string City,
    string Pincode,
    bool IsActive,
    IReadOnlyList<OpeningPeriodData> OpeningPeriods,
    IReadOnlyList<string>? CityAliases = null) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Events, "catalog.restaurant-changed");

    public IEnumerable<string> Problems() =>
    [
        .. Rules.Id(RestaurantId, nameof(RestaurantId)),
        .. Rules.Version(Version),
        .. Rules.Text(Name, 100, nameof(Name)),
        .. Rules.Text(AddressLine, 200, nameof(AddressLine)),
        .. Rules.Text(City, 100, nameof(City)),
        .. Rules.Text(Pincode, 6, nameof(Pincode)),
        .. CityAliases?.Count > 5 ? [$"{nameof(CityAliases)} has more than 5"] : Array.Empty<string>(),
        .. CityAliases?.SelectMany(alias => Rules.Text(alias, 100, nameof(CityAliases))) ?? [],
        .. OpeningPeriods is null ? [$"{nameof(OpeningPeriods)} is missing"] : Array.Empty<string>(),
    ];
}

/// <summary>A period in India time. It may end the next day.</summary>
public sealed record OpeningPeriodData(DayOfWeek Day, TimeOnly OpensAt, TimeOnly ClosesAt);

/// <summary>Changed items of one restaurant's menu, each with its own version.</summary>
public sealed record MenuChanged(Guid RestaurantId, IReadOnlyList<MenuItemData> Items) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Events, "catalog.menu-changed");

    public IEnumerable<string> Problems() =>
    [
        .. Rules.Id(RestaurantId, nameof(RestaurantId)),
        .. Items is null ? [$"{nameof(Items)} is missing"] : Items.SelectMany(item => item.Problems()),
    ];
}

public sealed record MenuItemData(
    Guid ItemId, int Version, string Name, decimal Price, bool IsAvailable, bool IsActive)
{
    public IEnumerable<string> Problems() =>
    [
        .. Rules.Id(ItemId, nameof(ItemId)),
        .. Rules.Version(Version),
        .. Rules.Text(Name, 100, nameof(Name)),
        .. Rules.Money(Price, nameof(Price)),
    ];
}
