namespace Methy.Services.Ordering.MenuCopy;

/// <summary>Whether a restaurant is open, by the same rule that Catalog uses. All times are India time.</summary>
public static class OpeningHours
{
    private static readonly TimeZoneInfo India = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    public static bool IsOpen(this CopiedRestaurant restaurant, DateTimeOffset moment)
    {
        var local = TimeZoneInfo.ConvertTime(moment, India);
        var day = local.DayOfWeek;
        var previousDay = (DayOfWeek)(((int)day + 6) % 7);
        var time = TimeOnly.FromDateTime(local.DateTime);

        // A closing time that is not later than the opening time falls on the next day.
        return restaurant.OpeningPeriods.Any(period =>
            (period.Day == day && period.OpensAt <= time
                && (time < period.ClosesAt || period.ClosesAt <= period.OpensAt))
            || (period.Day == previousDay && period.ClosesAt <= period.OpensAt && time < period.ClosesAt));
    }
}
