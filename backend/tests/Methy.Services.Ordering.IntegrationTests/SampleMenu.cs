using Methy.Services.Ordering.Data;
using Methy.Services.Ordering.MenuCopy;

namespace Methy.Services.Ordering.IntegrationTests;

/// <summary>A menu copy to order from. The clock of the tests says Wednesday lunch time.</summary>
public static class SampleMenu
{
    public static readonly Guid SpiceRoute = new("10000000-0000-0000-0000-000000000001");
    public static readonly Guid NightKitchen = new("10000000-0000-0000-0000-000000000002");

    public static readonly Guid Dosa = new("20000000-0000-0000-0000-000000000001");
    public static readonly Guid Idli = new("20000000-0000-0000-0000-000000000002");
    public static readonly Guid SoldOut = new("20000000-0000-0000-0000-000000000003");
    public static readonly Guid Removed = new("20000000-0000-0000-0000-000000000004");
    public static readonly Guid Biryani = new("20000000-0000-0000-0000-000000000005");

    public static void Add(OrderingDbContext database)
    {
        database.Add(Restaurant(SpiceRoute, "Spice Route", new TimeOnly(9, 0), new TimeOnly(22, 0)));
        database.Add(Restaurant(NightKitchen, "Night Kitchen", new TimeOnly(20, 0), new TimeOnly(2, 0)));
        database.AddRange(
            Item(Dosa, SpiceRoute, "Dosa", 120m),
            Item(Idli, SpiceRoute, "Idli", 60.50m),
            Item(SoldOut, SpiceRoute, "Sold out", 90m, available: false),
            Item(Removed, SpiceRoute, "Removed", 90m, active: false),
            Item(Biryani, NightKitchen, "Biryani", 250m));
    }

    private static CopiedRestaurant Restaurant(Guid id, string name, TimeOnly opens, TimeOnly closes)
    {
        var restaurant = new CopiedRestaurant
        {
            Id = id,
            Version = 1,
            Name = name,
            AddressLine = "1 MG Road",
            City = "Pune",
            Pincode = "411001",
            IsActive = true,
        };
        restaurant.OpeningPeriods.Add(
            new CopiedOpeningPeriod { Day = DayOfWeek.Wednesday, OpensAt = opens, ClosesAt = closes });
        return restaurant;
    }

    private static CopiedMenuItem Item(
        Guid id, Guid restaurant, string name, decimal price, bool available = true, bool active = true) => new()
        {
            Id = id,
            RestaurantId = restaurant,
            Version = 1,
            Name = name,
            Price = price,
            IsAvailable = available,
            IsActive = active,
        };
}
