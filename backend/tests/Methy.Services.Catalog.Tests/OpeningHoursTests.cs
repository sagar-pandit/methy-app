using System.Globalization;
using Methy.Services.Catalog.Restaurants;

namespace Methy.Services.Catalog.Tests;

public class OpeningHoursTests
{
    // 25 December 2026 is a Friday. Times without an offset below are India time.
    [Theory]
    [InlineData(DayOfWeek.Friday, "11:00", "23:00", "2026-12-25T11:00+05:30", true)]
    [InlineData(DayOfWeek.Friday, "11:00", "23:00", "2026-12-25T23:00+05:30", false)]
    [InlineData(DayOfWeek.Friday, "18:00", "02:00", "2026-12-25T17:59+05:30", false)]
    [InlineData(DayOfWeek.Friday, "18:00", "02:00", "2026-12-26T01:59+05:30", true)]
    [InlineData(DayOfWeek.Friday, "18:00", "02:00", "2026-12-26T02:00+05:30", false)]
    [InlineData(DayOfWeek.Friday, "18:00", "02:00", "2026-12-25T01:00+05:30", false)]
    [InlineData(DayOfWeek.Friday, "00:00", "00:00", "2026-12-25T12:00+05:30", true)]
    [InlineData(DayOfWeek.Saturday, "18:00", "02:00", "2026-12-27T01:00+05:30", true)]
    public void A_period_applies_from_opening_until_closing(
        DayOfWeek day, string opens, string closes, string moment, bool open)
    {
        Assert.Equal(open, IsOpen(moment, Period(day, opens, closes)));
    }

    [Theory]
    [InlineData("2026-12-25T13:00+05:30", true)]
    [InlineData("2026-12-25T16:00+05:30", false)]
    [InlineData("2026-12-25T20:00+05:30", true)]
    public void A_day_can_have_several_periods(string moment, bool open)
    {
        var lunch = Period(DayOfWeek.Friday, "12:00", "15:00");
        var dinner = Period(DayOfWeek.Friday, "19:00", "23:00");

        Assert.Equal(open, IsOpen(moment, lunch, dinner));
    }

    [Fact]
    public void Without_periods_a_restaurant_is_closed() => Assert.False(IsOpen("2026-12-25T13:00+05:30"));

    [Theory]
    // Thursday evening in UTC is already Friday in India.
    [InlineData("2026-12-24T20:00+00:00", "01:00", "02:00")]
    // A visitor five hours behind UTC, at half past midnight, sees the India morning.
    [InlineData("2026-12-25T00:30-05:00", "11:00", "12:00")]
    public void The_time_is_taken_in_India(string moment, string opens, string closes)
    {
        Assert.True(IsOpen(moment, Period(DayOfWeek.Friday, opens, closes)));
    }

    private static bool IsOpen(string moment, params OpeningPeriod[] periods) =>
        periods.AsQueryable().Any(OpeningHours.AppliesAt(DateTimeOffset.Parse(moment, CultureInfo.InvariantCulture)));

    private static OpeningPeriod Period(DayOfWeek day, string opens, string closes) => new()
    {
        Day = day,
        OpensAt = TimeOnly.Parse(opens, CultureInfo.InvariantCulture),
        ClosesAt = TimeOnly.Parse(closes, CultureInfo.InvariantCulture),
    };
}
