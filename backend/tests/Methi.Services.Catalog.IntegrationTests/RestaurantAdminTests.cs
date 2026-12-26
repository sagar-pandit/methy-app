using System.Net;
using System.Net.Http.Json;
using Methi.Messaging.Contracts;
using Methi.Services.Catalog.Administration;
using Methi.Services.Catalog.Editing;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.IntegrationTests;

/// <summary>Administrators add, open, change, close and find restaurants.</summary>
public class RestaurantAdminTests(CatalogFixture catalog)
{
    private const string Restaurants = TestCity.Admin + "/restaurants";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_restaurant_is_hidden_until_it_is_complete_and_activated()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var added = await city.AddRestaurantAsync("  Test Kitchen ");
        Assert.Equal(("Test Kitchen", false), (added.Name, added.IsActive));
        Assert.Empty(added.OpeningPeriods);
        Assert.Empty(added.MenuSections);

        Assert.Contains("opening hours and a dish", await RefusalAsync(city, added.Id, new { isActive = true }));
        await city.SetHoursAsync(added.Id);
        var section = await city.AddSectionAsync(added.Id);
        Assert.Contains("needs a dish", await RefusalAsync(city, added.Id, new { isActive = true }));
        var dish = await city.AddDishAsync(section.Id);
        Assert.Null(await city.BrowseAsync(added.Id));

        using var activated = await city.ChangeAsync(added.Id, new { isActive = true });

        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        var shown = await city.BrowseAsync(added.Id);
        Assert.True(shown!.IsOpen);
        Assert.Equal(dish.Id, Assert.Single(Assert.Single(shown.MenuSections).Items).Id);
        var news = await city.PublishedAsync<RestaurantChanged>(added.Id);
        Assert.Equal([(1, false), (2, false), (3, true)], news.Select(message => (message.Version, message.IsActive)));
    }

    [Fact]
    public async Task Hours_are_needed_too()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var restaurant = await city.AddRestaurantAsync();
        await city.AddDishAsync((await city.AddSectionAsync(restaurant.Id)).Id);

        Assert.Contains("needs opening hours", await RefusalAsync(city, restaurant.Id, new { isActive = true }));
    }

    [Fact]
    public async Task Of_several_identical_adds_at_once_one_wins()
    {
        await using var city = await TestCity.CreateAsync(catalog);

        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            using var response = await city.Administrator.PostAsJsonAsync(Restaurants, city.NewRestaurant(), Cancel);
            return response.StatusCode;
        }));

        Assert.Single(answers, HttpStatusCode.Created);
        Assert.Equal(5, answers.Count(answer => answer == HttpStatusCode.Conflict));
    }

    [Theory]
    [InlineData("""{"cuisine":"Cafe","addressLine":"1 Road","pincode":"411001","cityId":"CITY"}""")]
    [InlineData("""{"name":"  ","cuisine":"Cafe","addressLine":"1 Road","pincode":"411001","cityId":"CITY"}""")]
    [InlineData("""{"name":"A","cuisine":"Cafe","addressLine":"1 Road","pincode":"011001","cityId":"CITY"}""")]
    [InlineData("""{"name":"A","cuisine":"Cafe","addressLine":"1 Road","pincode":"4110011","cityId":"CITY"}""")]
    [InlineData("""{"name":"A","cuisine":"Cafe","addressLine":"1 Road","pincode":"411001"}""")]
    [InlineData("""{"name":"A","cuisine":"Cafe","addressLine":"1 Road","pincode":"411001","cityId":"0b6f7a1e-0000-4000-8000-00000000dead"}""")]
    public async Task A_wrong_restaurant_is_refused(string body)
    {
        await using var city = await TestCity.CreateAsync(catalog);

        using var response = await city.Administrator.PostAsync(
            Restaurants, TestCity.Json(body.Replace("CITY", city.Id.ToString(), StringComparison.Ordinal)), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Each_detail_changes_alone()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var elsewhere = await city.AddCityAsync();

        await ChangedAsync(city, kitchen.Restaurant, new { name = " New Name " });
        await ChangedAsync(city, kitchen.Restaurant, new { cuisine = "Thai" });
        await ChangedAsync(city, kitchen.Restaurant, new { addressLine = "2 New Road" });
        await ChangedAsync(city, kitchen.Restaurant, new { pincode = "560001" });
        var after = await ChangedAsync(city, kitchen.Restaurant, new { cityId = elsewhere });

        Assert.Equal(
            ("New Name", "Thai", "2 New Road", "560001", elsewhere, true),
            (after.Name, after.Cuisine, after.AddressLine, after.Pincode, after.CityId, after.IsActive));
        Assert.Single(after.OpeningPeriods);
        var news = (await city.PublishedAsync<RestaurantChanged>(kitchen.Restaurant))[^1];
        Assert.Equal((8, "New Name", after.City), (news.Version, news.Name, news.City));
        Assert.Equal("New Name", (await city.BrowseAsync(kitchen.Restaurant))!.Name);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"name":null}""")]
    [InlineData("""{"name":" "}""")]
    [InlineData("""{"pincode":"abc"}""")]
    [InlineData("""{"pincode":""}""")]
    [InlineData("""{"cityId":"0b6f7a1e-0000-4000-8000-00000000dead"}""")]
    public async Task A_wrong_change_is_refused(string body)
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var restaurant = await city.AddRestaurantAsync();

        using var response = await city.Administrator.PatchAsync(
            $"{Restaurants}/{restaurant.Id}", TestCity.Json(body), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Closing_and_opening_can_be_repeated_and_keep_the_menu()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var before = (await city.PublishedAsync<RestaurantChanged>(kitchen.Restaurant)).Count;

        await ChangedAsync(city, kitchen.Restaurant, new { isActive = false });
        await ChangedAsync(city, kitchen.Restaurant, new { isActive = false });
        Assert.Null(await city.BrowseAsync(kitchen.Restaurant));
        await ChangedAsync(city, kitchen.Restaurant, new { isActive = true });
        await ChangedAsync(city, kitchen.Restaurant, new { isActive = true });

        Assert.Single((await city.BrowseAsync(kitchen.Restaurant))!.MenuSections);
        // The repeats published nothing.
        Assert.Equal(before + 2, (await city.PublishedAsync<RestaurantChanged>(kitchen.Restaurant)).Count);
    }

    [Fact]
    public async Task An_active_restaurant_needs_an_active_city()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var active = await city.PrepareAsync("Active");
        var waiting = await city.PrepareAsync("Waiting", activate: false);
        var closed = await city.AddCityAsync();
        await SetCityAsync(city, closed, isActive: false);

        Assert.Contains("active city", await RefusalAsync(city, active.Restaurant, new { cityId = closed }));
        await ChangedAsync(city, waiting.Restaurant, new { cityId = closed });
        Assert.Contains("active city", await RefusalAsync(city, waiting.Restaurant, new { isActive = true }));
        Assert.Equal(HttpStatusCode.Conflict, await SetCityAsync(city, city.Id, isActive: false));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_city_cannot_close_while_a_restaurant_opens_in_it_or_moves_to_it(bool moves)
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync(activate: moves);
        for (var round = 0; round < 8; round++)
        {
            var target = await city.AddCityAsync();
            if (!moves)
            {
                await ChangedAsync(city, kitchen.Restaurant, new { isActive = false });
                await ChangedAsync(city, kitchen.Restaurant, new { cityId = target });
            }

            object change = moves ? new { cityId = target } : new { isActive = true };
            var closing = SetCityAsync(city, target, isActive: false);
            using var opening = await city.ChangeAsync(kitchen.Restaurant, change);
            var closed = await closing;

            Assert.Contains(opening.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
            Assert.False(opening.IsSuccessStatusCode && closed == HttpStatusCode.OK, "both went through");
            Assert.False(await city.QueryAsync(database => database.Restaurants.AnyAsync(
                row => row.IsActive && !row.City.IsActive, Cancel)));
        }
    }

    [Fact]
    public async Task A_city_row_written_since_it_was_read_stops_the_city_from_closing()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync(activate: false);

        // The same steps as a deactivation, with a restaurant opening between the check and the save.
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => city.QueryAsync(async database =>
        {
            var row = await database.Cities.SingleAsync(candidate => candidate.Id == city.Id, Cancel);
            await ChangedAsync(city, kitchen.Restaurant, new { isActive = true });
            row.IsActive = false;
            return await database.SaveChangesAsync(Cancel);
        }));
    }

    [Fact]
    public async Task The_name_and_address_of_another_restaurant_are_taken()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        await city.AddRestaurantAsync("First");
        var second = await city.AddRestaurantAsync("Second");

        Assert.Contains("already has a restaurant", await RefusalAsync(city, second.Id, new { name = "FIRST" }));
    }

    [Fact]
    public async Task Changes_at_the_same_moment_are_saved_or_told_to_try_again()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var restaurant = await city.AddRestaurantAsync();

        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(async number =>
        {
            using var response = await city.ChangeAsync(restaurant.Id, new { cuisine = $"Cuisine {number}" });
            return response.StatusCode;
        }));

        var saved = answers.Count(answer => answer == HttpStatusCode.OK);
        Assert.InRange(saved, 1, 6);
        Assert.Equal(6 - saved, answers.Count(answer => answer == HttpStatusCode.Conflict));
        // Every change that was confirmed has a version of its own.
        Assert.Equal(1 + saved, (await city.PublishedAsync<RestaurantChanged>(restaurant.Id))[^1].Version);
    }

    [Fact]
    public async Task The_list_has_pages_and_filters_and_leads_to_the_details()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var active = await city.PrepareAsync("B Active");
        var inactive = await city.AddRestaurantAsync("A Inactive");
        await city.AddRestaurantAsync("C Inactive");

        var all = await ListAsync(city, $"cityId={city.Id}&pageSize=2");
        var rest = await ListAsync(city, $"cityId={city.Id}&pageSize=2&page=2");
        var open = await ListAsync(city, $"cityId={city.Id}&isActive=true");
        var closed = await ListAsync(city, $"cityId={city.Id}&isActive=false");
        var everywhere = await ListAsync(city, "isActive=false");

        Assert.Equal((3, "A Inactive", "B Active"), (all.TotalCount, all.Items[0].Name, all.Items[1].Name));
        Assert.Equal("C Inactive", Assert.Single(rest.Items).Name);
        Assert.Equal(active.Restaurant, Assert.Single(open.Items).Id);
        Assert.Equal(2, closed.TotalCount);
        // The sample data has an inactive one as well.
        Assert.True(everywhere.TotalCount > closed.TotalCount);
        var details = await city.Administrator.GetFromJsonAsync<ManagedRestaurant>(
            $"{Restaurants}/{inactive.Id}", Cancel);
        Assert.Equal(("A Inactive", false), (details!.Name, details.IsActive));
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=51")]
    [InlineData("cityId=abc")]
    [InlineData("isActive=maybe")]
    public async Task A_wrong_list_is_refused(string query)
    {
        await using var city = await TestCity.CreateAsync(catalog);

        using var response = await city.Administrator.GetAsync($"{Restaurants}?{query}", Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_restaurant_is_not_found()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var unknown = Guid.NewGuid();

        using var get = await city.Administrator.GetAsync($"{Restaurants}/{unknown}", Cancel);
        using var change = await city.ChangeAsync(unknown, new { name = "A" });

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, change.StatusCode);
    }

    [Theory]
    [InlineData("someone", "restaurant-staff", HttpStatusCode.Forbidden)]
    [InlineData("someone", "customer", HttpStatusCode.Forbidden)]
    [InlineData(null, "", HttpStatusCode.Unauthorized)]
    public async Task Only_administrators_manage_restaurants(string? userId, string role, HttpStatusCode expected)
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        using var client = city.CreateClient(userId, role);

        using var list = await client.GetAsync(Restaurants, Cancel);
        using var add = await client.PostAsJsonAsync(Restaurants, city.NewRestaurant("Another"), Cancel);
        using var change = await client.PatchAsJsonAsync(
            $"{Restaurants}/{kitchen.Restaurant}", new { isActive = false }, Cancel);
        using var remove = await client.DeleteAsync($"{TestCity.Admin}/menu-items/{kitchen.Dish}", Cancel);

        Assert.All([list, add, change, remove], response => Assert.Equal(expected, response.StatusCode));
    }

    private static async Task<ManagedRestaurant> ChangedAsync(TestCity city, Guid restaurant, object change)
    {
        using var response = await city.ChangeAsync(restaurant, change);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ManagedRestaurant>(Cancel))!;
    }

    private static async Task<string> RefusalAsync(TestCity city, Guid restaurant, object change)
    {
        using var response = await city.ChangeAsync(restaurant, change);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        return await response.Content.ReadAsStringAsync(Cancel);
    }

    private static async Task<HttpStatusCode> SetCityAsync(TestCity city, Guid id, bool isActive)
    {
        using var response = await city.Administrator.PatchAsJsonAsync(
            $"{TestCity.Admin}/cities/{id}", new { isActive }, Cancel);
        return response.StatusCode;
    }

    private static async Task<ManagedRestaurantPage> ListAsync(TestCity city, string query) =>
        (await city.Administrator.GetFromJsonAsync<ManagedRestaurantPage>($"{Restaurants}?{query}", Cancel))!;
}
