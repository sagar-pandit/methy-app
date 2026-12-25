using System.Net;
using System.Net.Http.Json;

namespace Methy.Services.Catalog.IntegrationTests;

public class GetRestaurantTests(CatalogFixture catalog)
{
    private const string BananaLeaf = "10000000-0000-0000-0000-000000000011";
    private const string ComingSoonDiner = "10000000-0000-0000-0000-000000000006";
    private const string Inactive = "10000000-0000-0000-0000-000000000051";

    [Fact]
    public async Task A_restaurant_has_its_details_and_status()
    {
        var restaurant = await GetAsync(BananaLeaf);

        Assert.Equal(("Banana Leaf", "South Indian", true), (restaurant.Name, restaurant.Cuisine, restaurant.IsOpen));
        Assert.Equal(new Address("14 Marine Drive", "Kochi", "682031"), restaurant.Address);
    }

    [Fact]
    public async Task Opening_hours_start_on_Monday_and_follow_the_clock_within_a_day()
    {
        var restaurant = await GetAsync(BananaLeaf);

        string[] week = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
        var expected = week.SelectMany(day => new[]
        {
            new Period(day, "12:00:00", "15:00:00"),
            new Period(day, "19:00:00", "23:00:00"),
        });
        Assert.Equal(expected, restaurant.OpeningPeriods);
    }

    [Fact]
    public async Task The_menu_keeps_its_order_and_leaves_out_inactive_items_and_empty_sections()
    {
        var menu = (await GetAsync(BananaLeaf)).MenuSections;

        Assert.Equal(["Tiffin", "Rice", "Drinks"], menu.Select(section => section.Name));
        Assert.Equal(
            ["Idli (2 pieces)", "Masala Dosa", "Egg Dosa", "Biryani (half)", "Biryani (full)", "Chicken Biryani",
                "Filter Coffee", "Buttermilk"],
            menu.SelectMany(section => section.Items).Select(item => item.Name));
    }

    [Fact]
    public async Task Items_show_their_price_food_type_and_availability()
    {
        var items = (await GetAsync(BananaLeaf)).MenuSections.SelectMany(section => section.Items).ToList();

        var eggDosa = items.Single(item => item.Name == "Egg Dosa");
        Assert.Equal((130m, false, true), (eggDosa.Price, eggDosa.IsVegetarian, eggDosa.IsAvailable));
        var coffee = items.Single(item => item.Name == "Filter Coffee");
        Assert.Equal((40m, true, false), (coffee.Price, coffee.IsVegetarian, coffee.IsAvailable));
    }

    [Fact]
    public async Task A_restaurant_can_have_an_empty_menu()
    {
        var restaurant = await GetAsync(ComingSoonDiner);

        Assert.Empty(restaurant.MenuSections);
    }

    [Theory]
    [InlineData("99999999-9999-9999-9999-999999999999")]
    [InlineData(Inactive)]
    public async Task Unknown_and_inactive_restaurants_are_not_found(string id)
    {
        using var client = catalog.CreateClient();

        using var response = await client.GetAsync($"/api/v1/restaurants/{id}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private async Task<Details> GetAsync(string id)
    {
        using var client = catalog.CreateClient();
        using var response = await client.GetAsync($"/api/v1/restaurants/{id}", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Details>(TestContext.Current.CancellationToken))!;
    }

    private sealed record Details(
        Guid Id, string Name, string Cuisine, bool IsOpen, Address Address,
        List<Period> OpeningPeriods, List<Section> MenuSections);

    private sealed record Address(string Line, string City, string Pincode);

    private sealed record Period(string Day, string OpensAt, string ClosesAt);

    private sealed record Section(Guid Id, string Name, List<Item> Items);

    private sealed record Item(
        Guid Id, string Name, string Description, decimal Price, bool IsVegetarian, bool IsAvailable);
}
