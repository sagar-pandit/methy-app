using Methi.Services.Ordering.MenuCopy;
using Methi.Services.Ordering.Orders;

namespace Methi.Services.Ordering.Tests;

public class CheckoutRulesTests
{
    [Theory]
    [InlineData("Bengaluru", true)]
    [InlineData("  bengaluru ", true)]
    [InlineData("BANGALORE", true)]
    [InlineData("Mumbai", false)]
    [InlineData("Bengalru", false)]
    public void Delivery_stays_in_the_restaurants_city(string city, bool accepted)
    {
        var restaurant = new CopiedRestaurant
        {
            Name = "Test",
            AddressLine = "1 MG Road",
            City = "Bengaluru",
            CityAliases = ["Bangalore"],
            Pincode = "560001",
            IsActive = true,
        };
        // Open all of Wednesday.
        restaurant.OpeningPeriods.Add(new CopiedOpeningPeriod { Day = DayOfWeek.Wednesday });
        var request = new CheckoutRequest(
            Guid.NewGuid(), [], new DeliveryRequest("12 Lake Road", city, "560001", "9876543210"), "tok_approve");

        var refusal = CheckoutRules.Refusal(
            request,
            restaurant,
            new Dictionary<Guid, CopiedMenuItem>(),
            new DateTimeOffset(2026, 12, 23, 13, 0, 0, TimeSpan.FromHours(5.5)));

        Assert.Equal(accepted ? null : "delivery-city-mismatch", refusal?.Code);
        Assert.Equal(accepted ? null : "Bengaluru", refusal?.City);
    }
}
