using System.Net;
using System.Net.Http.Json;
using Methi.Messaging.Contracts;
using Methi.Services.Catalog.Editing;

namespace Methi.Services.Catalog.IntegrationTests;

/// <summary>Staff reach their own restaurant, and nothing else.</summary>
public class StaffMenuTests(CatalogFixture catalog)
{
    private const string Hours = TestCity.Own + "/opening-hours";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Staff_see_their_whole_restaurant_also_while_it_is_inactive()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var (staff, _) = await city.HireAsync(kitchen.Restaurant);
        await city.AddSectionAsync(kitchen.Restaurant, "Empty");
        using var closed = await city.ChangeAsync(kitchen.Restaurant, new { isActive = false });

        var seen = (await staff.GetFromJsonAsync<ManagedRestaurant>(TestCity.Own, Cancel))!;
        using var change = await staff.PatchAsJsonAsync(
            $"{TestCity.Own}/menu-items/{kitchen.Dish}", new { price = 99 }, Cancel);

        Assert.Equal((kitchen.Restaurant, false), (seen.Id, seen.IsActive));
        Assert.Single(seen.OpeningPeriods);
        Assert.Equal(["Mains", "Empty"], seen.MenuSections.Select(section => section.Name));
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
    }

    [Fact]
    public async Task Another_restaurants_menu_is_not_found_and_not_changed()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var own = await city.PrepareAsync("Own");
        var other = await city.PrepareAsync("Other");
        var (staff, _) = await city.HireAsync(own.Restaurant);

        using var section = await staff.PatchAsJsonAsync(
            $"{TestCity.Own}/menu-sections/{other.Section}", new { name = "Mine" }, Cancel);
        using var add = await staff.PostAsJsonAsync(
            $"{TestCity.Own}/menu-sections/{other.Section}/items",
            new { name = "Mine", price = 1, isVegetarian = true },
            Cancel);
        using var dish = await staff.PatchAsJsonAsync(
            $"{TestCity.Own}/menu-items/{other.Dish}", new { price = 1 }, Cancel);
        using var remove = await staff.DeleteAsync($"{TestCity.Own}/menu-items/{other.Dish}", Cancel);

        Assert.All(
            [section, add, dish, remove], response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        var menu = Assert.Single((await city.BrowseAsync(other.Restaurant))!.MenuSections);
        Assert.Equal(("Mains", 200m), (menu.Name, Assert.Single(menu.Items).Price));
    }

    [Fact]
    public async Task Without_the_role_or_an_active_link_everything_is_refused()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var (left, userId) = await city.HireAsync(kitchen.Restaurant);
        using var removed = await city.Administrator.DeleteAsync(
            $"{TestCity.Admin}/restaurants/{kitchen.Restaurant}/staff/{userId}", Cancel);
        var (_, linked) = await city.HireAsync(kitchen.Restaurant);
        using var neverLinked = city.CreateClient("nobody", "restaurant-staff");
        using var withoutRole = city.CreateClient(linked, "customer");
        using var visitor = city.CreateClient(null);

        Assert.All(await TryAllAsync(left, kitchen), answer => Assert.Equal(HttpStatusCode.Forbidden, answer));
        Assert.All(await TryAllAsync(neverLinked, kitchen), answer => Assert.Equal(HttpStatusCode.Forbidden, answer));
        Assert.All(await TryAllAsync(withoutRole, kitchen), answer => Assert.Equal(HttpStatusCode.Forbidden, answer));
        Assert.All(await TryAllAsync(visitor, kitchen), answer => Assert.Equal(HttpStatusCode.Unauthorized, answer));
        Assert.Equal(200m, (await city.BrowseAsync(kitchen.Restaurant))!.MenuSections[0].Items[0].Price);
    }

    [Fact]
    public async Task New_hours_replace_the_week_and_an_empty_week_means_closed()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var (staff, _) = await city.HireAsync(kitchen.Restaurant);
        Assert.True((await city.BrowseAsync(kitchen.Restaurant))!.IsOpen);

        using var evening = await staff.PutAsync(Hours, TestCity.Json(
            """{"periods":[{"day":"Friday","opensAt":"18:00:00","closesAt":"02:00:00"}]}"""), Cancel);
        Assert.Equal(HttpStatusCode.NoContent, evening.StatusCode);
        Assert.Equal("Friday", Assert.Single((await city.BrowseAsync(kitchen.Restaurant))!.OpeningPeriods).Day);

        using var none = await staff.PutAsync(Hours, TestCity.Json("""{"periods":[]}"""), Cancel);
        Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);
        var shown = (await city.BrowseAsync(kitchen.Restaurant))!;
        Assert.False(shown.IsOpen);
        Assert.Empty(shown.OpeningPeriods);
        Assert.Empty((await city.PublishedAsync<RestaurantChanged>(kitchen.Restaurant))[^1].OpeningPeriods);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"periods":[{"day":"Someday","opensAt":"10:00:00","closesAt":"11:00:00"}]}""")]
    [InlineData("""{"periods":[{"day":"Friday","opensAt":"10:00:00"}]}""")]
    public async Task Wrong_hours_are_refused(string body)
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var (staff, _) = await city.HireAsync(kitchen.Restaurant);

        using var response = await staff.PutAsync(Hours, TestCity.Json(body), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<List<HttpStatusCode>> TryAllAsync(HttpClient client, Kitchen kitchen)
    {
        const string sections = TestCity.Own + "/menu-sections";
        var dish = $"{TestCity.Own}/menu-items/{kitchen.Dish}";
        using var view = await client.GetAsync(TestCity.Own, Cancel);
        using var hours = await client.PutAsync(Hours, TestCity.Json("""{"periods":[]}"""), Cancel);
        using var addSection = await client.PostAsJsonAsync(sections, new { name = "A" }, Cancel);
        using var section = await client.PatchAsJsonAsync($"{sections}/{kitchen.Section}", new { name = "A" }, Cancel);
        using var addDish = await client.PostAsJsonAsync(
            $"{sections}/{kitchen.Section}/items", new { name = "A", price = 1, isVegetarian = true }, Cancel);
        using var change = await client.PatchAsJsonAsync(dish, new { price = 1 }, Cancel);
        using var remove = await client.DeleteAsync(dish, Cancel);
        return [.. new[] { view, hours, addSection, section, addDish, change, remove }
            .Select(response => response.StatusCode)];
    }
}
