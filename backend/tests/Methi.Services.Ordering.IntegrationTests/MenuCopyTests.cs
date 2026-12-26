using Methi.Messaging.Contracts;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.IntegrationTests;

public class MenuCopyTests(ContainerStack stack)
{
    private static readonly Guid Restaurant = Guid.NewGuid();
    private static readonly Guid Item = Guid.NewGuid();

    [Fact]
    public async Task A_restaurant_and_its_menu_are_copied()
    {
        await using var app = await OrderingApp.StartAsync(stack);

        await app.PublishAsync(Details(version: 1, name: "Spice Route"));
        await app.PublishAsync(Menu(version: 1, price: 120m));

        await WaitForAsync(app, "Spice Route", 120m);
        var copy = await app.QueryAsync(database => database.Restaurants
            .Include(restaurant => restaurant.OpeningPeriods)
            .SingleAsync(TestContext.Current.CancellationToken));
        Assert.Equal(new TimeOnly(9, 0), Assert.Single(copy.OpeningPeriods).OpensAt);
    }

    [Fact]
    public async Task Older_news_is_ignored()
    {
        await using var app = await OrderingApp.StartAsync(stack);
        await app.PublishAsync(Details(version: 2, name: "New name"));
        await app.PublishAsync(Menu(version: 2, price: 150m));
        await WaitForAsync(app, "New name", 150m);

        await app.PublishAsync(Details(version: 1, name: "Old name"));
        await app.PublishAsync(Menu(version: 1, price: 90m));
        // Handled one at a time and in order, so this one arrives after the two old ones.
        await app.PublishAsync(Menu(version: 1, price: 1m, item: Guid.NewGuid()));
        await ContainerStack.EventuallyAsync(
            async () => await app.QueryAsync(database => database.MenuItems.CountAsync()) == 2, "all were read");

        await WaitForAsync(app, "New name", 150m);
    }

    [Fact]
    public async Task The_same_version_repairs_the_copy()
    {
        await using var app = await OrderingApp.StartAsync(stack);
        await app.PublishAsync(Details(version: 1, name: "Wrong"));
        await app.PublishAsync(Menu(version: 1, price: 1m));
        await WaitForAsync(app, "Wrong", 1m);

        await app.PublishAsync(Details(version: 1, name: "Right"));
        await app.PublishAsync(Menu(version: 1, price: 100m));

        await WaitForAsync(app, "Right", 100m);
    }

    [Fact]
    public async Task Items_may_arrive_before_their_restaurant()
    {
        await using var app = await OrderingApp.StartAsync(stack);

        await app.PublishAsync(Menu(version: 1, price: 80m));
        await app.PublishAsync(Details(version: 1, name: "Late"));

        await WaitForAsync(app, "Late", 80m);
    }

    [Fact]
    public async Task The_citys_alternative_names_are_copied()
    {
        await using var app = await OrderingApp.StartAsync(stack);

        await app.PublishAsync(Details(version: 1, name: "Spice Route") with { CityAliases = ["Poona"] });

        await ContainerStack.EventuallyAsync(
            async () => await app.QueryAsync(async database =>
                (await database.Restaurants.SingleOrDefaultAsync())?.CityAliases is ["Poona"]),
            "the alternative name was copied");
    }

    [Fact]
    public void A_message_from_before_cities_had_alternative_names_is_still_read()
    {
        var message = System.Text.Json.JsonSerializer.Deserialize<RestaurantChanged>(
            """
            {"restaurantId":"10000000-0000-0000-0000-000000000001","version":1,"name":"A","addressLine":"1",
             "city":"Pune","pincode":"411001","isActive":true,"openingPeriods":[]}
            """,
            MessageJson.Options)!;

        Assert.Null(message.CityAliases);
        Assert.Empty(message.Problems());
        Assert.NotEmpty((message with { CityAliases = [""] }).Problems());
        Assert.NotEmpty((message with { CityAliases = ["a", "b", "c", "d", "e", "f"] }).Problems());
    }

    private static RestaurantChanged Details(int version, string name) => new(
        Restaurant, version, name, "1 MG Road", "Pune", "411001", IsActive: true,
        [new OpeningPeriodData(DayOfWeek.Wednesday, new TimeOnly(9, 0), new TimeOnly(22, 0))]);

    private static MenuChanged Menu(int version, decimal price, Guid? item = null) => new(
        Restaurant,
        [new MenuItemData(item ?? Item, version, "Dosa", price, IsAvailable: true, IsActive: true)]);

    private static Task WaitForAsync(OrderingApp app, string name, decimal price) => ContainerStack.EventuallyAsync(
        async () => await app.QueryAsync(async database =>
            await database.Restaurants.AnyAsync(restaurant => restaurant.Name == name)
            && await database.MenuItems.AnyAsync(row => row.Id == Item && row.Price == price)),
        $"the copy shows {name} at {price}");
}
