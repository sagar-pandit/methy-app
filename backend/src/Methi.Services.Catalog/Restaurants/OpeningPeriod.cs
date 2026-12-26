namespace Methi.Services.Catalog.Restaurants;

/// <summary>
/// Weekly opening hours in India time. A closing time that is not later than the opening time
/// falls on the next day, so equal times mean open for 24 hours.
/// </summary>
public class OpeningPeriod
{
    public int Id { get; init; }
    public Guid RestaurantId { get; init; }

    /// <summary>The day the period starts.</summary>
    public DayOfWeek Day { get; init; }

    /// <summary>Included in the period.</summary>
    public TimeOnly OpensAt { get; init; }

    /// <summary>Not included in the period.</summary>
    public TimeOnly ClosesAt { get; init; }
}
