using System.Linq.Expressions;

namespace Methy.Services.Catalog.Restaurants;

/// <summary>Decides whether a restaurant is open. All restaurants use India time.</summary>
public static class OpeningHours
{
    private static readonly TimeZoneInfo India = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    /// <summary>
    /// Matches the opening periods that include the given moment. The database query and the unit
    /// tests use this one rule.
    /// </summary>
    public static Expression<Func<OpeningPeriod, bool>> AppliesAt(DateTimeOffset moment)
    {
        var local = TimeZoneInfo.ConvertTime(moment, India);
        var day = local.DayOfWeek;
        var previousDay = (DayOfWeek)(((int)day + 6) % 7);
        // Whole seconds, like the stored times, so that the database does not round the time up.
        var time = new TimeOnly(local.Hour, local.Minute, local.Second);

        // A closing time that is not later than the opening time falls on the next day.
        return period =>
            (period.Day == day && period.OpensAt <= time
                && (time < period.ClosesAt || period.ClosesAt <= period.OpensAt))
            || (period.Day == previousDay && period.ClosesAt <= period.OpensAt && time < period.ClosesAt);
    }
}
