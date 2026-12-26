using Methi.Services.Ordering.MenuCopy;

namespace Methi.Services.Ordering.Tests;

public class OpeningHoursTests
{
    // 2026-12-23 is a Wednesday. All times are India time.
    [Theory]
    [InlineData("09:00", "22:00", "2026-12-23T08:59", false)]
    [InlineData("09:00", "22:00", "2026-12-23T09:00", true)]
    [InlineData("09:00", "22:00", "2026-12-23T22:00", false)]
    [InlineData("20:00", "02:00", "2026-12-23T23:59", true)]
    [InlineData("20:00", "02:00", "2026-12-24T01:59", true)]
    [InlineData("20:00", "02:00", "2026-12-24T02:00", false)]
    [InlineData("20:00", "02:00", "2026-12-23T01:00", false)]
    [InlineData("00:00", "00:00", "2026-12-23T12:00", true)]
    public void A_restaurant_is_open_within_its_periods(string opens, string closes, string india, bool open)
    {
        var restaurant = new CopiedRestaurant
        {
            Name = "Test",
            AddressLine = "1 MG Road",
            City = "Pune",
            Pincode = "411001",
        };
        restaurant.OpeningPeriods.Add(new CopiedOpeningPeriod
        {
            Day = DayOfWeek.Wednesday,
            OpensAt = TimeOnly.Parse(opens),
            ClosesAt = TimeOnly.Parse(closes),
        });
        var moment = new DateTimeOffset(DateTime.Parse(india), TimeSpan.FromHours(5.5)).ToUniversalTime();

        Assert.Equal(open, restaurant.IsOpen(moment));
    }
}
