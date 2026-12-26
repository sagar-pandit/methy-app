using System.Net;
using System.Net.Http.Json;
using Methi.Messaging.Contracts;
using Methi.Services.Catalog.Editing;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.IntegrationTests;

/// <summary>Every change of a menu, made by an administrator and by staff: the rules are the same.</summary>
public class MenuTests(CatalogFixture catalog)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Sections_and_dishes_are_added_last_or_where_asked(bool asStaff)
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var menu = await OpenMenuAsync(city, kitchen, asStaff);

        var drinks = await menu.SentAsync<ManagedMenuSection>(menu.Sections, new { name = " Drinks " });
        var starters = await menu.SentAsync<ManagedMenuSection>(menu.Sections, new { name = "Starters", position = 0 });
        var tea = await menu.SentAsync<ManagedMenuItem>(
            menu.ItemsOf(drinks.Id), new { name = "Tea", price = 20.5, isVegetarian = true });
        var soup = await menu.SentAsync<ManagedMenuItem>(menu.ItemsOf(kitchen.Section), new
        {
            name = "Soup",
            description = " Hot ",
            price = 80,
            isVegetarian = false,
            isAvailable = false,
            position = 0,
        });

        Assert.Equal(("Drinks", 2, 0), (drinks.Name, drinks.Position, starters.Position));
        Assert.Equal(("", 20.5m, true, 1), (tea.Description, tea.Price, tea.IsAvailable, tea.Position));
        // Starters has no dish, so customers do not see it.
        var shown = (await city.BrowseAsync(kitchen.Restaurant))!.MenuSections;
        Assert.Equal(["Mains", "Drinks"], shown.Select(section => section.Name));
        Assert.Equal(["Soup", "Thali"], shown[0].Items.Select(item => item.Name));
        Assert.Equal(("Hot", false, false), (shown[0].Items[0].Description, soup.IsVegetarian, soup.IsAvailable));
        var news = await city.PublishedAsync<MenuChanged>(kitchen.Restaurant);
        Assert.Equal(
            new MenuItemData(soup.Id, 1, "Soup", 80m, IsAvailable: false, IsActive: true),
            Assert.Single(news[^1].Items));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_dish_changes_only_in_what_is_sent_and_can_be_removed(bool asStaff)
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var menu = await OpenMenuAsync(city, kitchen, asStaff);
        var dish = menu.Item(kitchen.Dish);

        await menu.ChangedAsync<ManagedMenuItem>(dish, new { price = 250 });
        await menu.ChangedAsync<ManagedMenuItem>(dish, new { name = " Big Thali ", description = "For two" });
        await menu.ChangedAsync<ManagedMenuItem>(dish, new { isVegetarian = false, isAvailable = false });
        var after = await menu.ChangedAsync<ManagedMenuItem>(dish, new { position = 7, description = "" });

        Assert.Equal(new ManagedMenuItem(kitchen.Dish, "Big Thali", "", 250m, false, false, 7, 5), after);

        using var removed = await menu.Client.DeleteAsync(dish, Cancel);
        using var again = await menu.Client.DeleteAsync(dish, Cancel);
        using var change = await menu.Client.PatchAsJsonAsync(dish, new { price = 1 }, Cancel);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, change.StatusCode);
        // The restaurant stays active without a dish.
        Assert.Empty((await city.BrowseAsync(kitchen.Restaurant))!.MenuSections);
        var news = Assert.Single((await city.PublishedAsync<MenuChanged>(kitchen.Restaurant))[^1].Items);
        Assert.Equal((6, false), (news.Version, news.IsActive));

        // Its name is free again, for a new dish.
        var next = await menu.SentAsync<ManagedMenuItem>(
            menu.ItemsOf(kitchen.Section), new { name = "Big Thali", price = 10, isVegetarian = true });
        Assert.NotEqual(kitchen.Dish, next.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_section_is_renamed_and_moved(bool asStaff)
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var menu = await OpenMenuAsync(city, kitchen, asStaff);

        await menu.ChangedAsync<ManagedMenuSection>(menu.Section(kitchen.Section), new { name = "Meals" });
        var after = await menu.ChangedAsync<ManagedMenuSection>(menu.Section(kitchen.Section), new { position = 5 });

        Assert.Equal(("Meals", 5), (after.Name, after.Position));
        Assert.Single(after.Items);
        Assert.Equal("Meals", Assert.Single((await city.BrowseAsync(kitchen.Restaurant))!.MenuSections).Name);
    }

    [Fact]
    public async Task Names_are_unique_and_of_several_identical_adds_at_once_one_wins()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var menu = await OpenMenuAsync(city, kitchen, asStaff: true);

        Assert.Equal(1, await CreatedOfSixAsync(menu, menu.Sections, new { name = "Drinks" }));
        Assert.Equal(1, await CreatedOfSixAsync(
            menu, menu.ItemsOf(kitchen.Section), new { name = "Tea", price = 20, isVegetarian = true }));
        using var section = await menu.Client.PatchAsJsonAsync(
            menu.Section(kitchen.Section), new { name = "drinks" }, Cancel);
        using var dish = await menu.Client.PatchAsJsonAsync(menu.Item(kitchen.Dish), new { name = "TEA" }, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, section.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, dish.StatusCode);
    }

    [Fact]
    public async Task Changes_of_a_dish_at_the_same_moment_are_saved_or_told_to_try_again()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var menu = await OpenMenuAsync(city, kitchen, asStaff: true);

        var answers = await Task.WhenAll(Enumerable.Range(1, 6).Select(async price =>
        {
            using var response = await menu.Client.PatchAsJsonAsync(menu.Item(kitchen.Dish), new { price }, Cancel);
            return response.StatusCode;
        }));

        var saved = answers.Count(answer => answer == HttpStatusCode.OK);
        Assert.Equal(6 - saved, answers.Count(answer => answer == HttpStatusCode.Conflict));
        var news = (await city.PublishedAsync<MenuChanged>(kitchen.Restaurant))[^1];
        Assert.Equal(1 + saved, Assert.Single(news.Items).Version);
    }

    [Fact]
    public async Task A_section_changed_since_it_was_read_is_not_overwritten()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var menu = await OpenMenuAsync(city, kitchen, asStaff: true);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => city.QueryAsync(async database =>
        {
            var section = await database.Restaurants.SelectMany(row => row.MenuSections)
                .SingleAsync(row => row.Id == kitchen.Section, Cancel);
            await menu.ChangedAsync<ManagedMenuSection>(menu.Section(kitchen.Section), new { name = "First" });
            section.Name = "Second";
            return await database.SaveChangesAsync(Cancel);
        }));
    }

    [Theory]
    [InlineData("""{"price":10,"isVegetarian":true}""")]
    [InlineData("""{"name":"  ","price":10,"isVegetarian":true}""")]
    [InlineData("""{"name":"A","isVegetarian":true}""")]
    [InlineData("""{"name":"A","price":10}""")]
    [InlineData("""{"name":"A","price":0,"isVegetarian":true}""")]
    [InlineData("""{"name":"A","price":-1,"isVegetarian":true}""")]
    [InlineData("""{"name":"A","price":100001,"isVegetarian":true}""")]
    [InlineData("""{"name":"A","price":10.555,"isVegetarian":true}""")]
    [InlineData("""{"name":"A","price":10,"isVegetarian":true,"position":-1}""")]
    public async Task A_wrong_dish_is_refused(string body)
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var menu = await OpenMenuAsync(city, kitchen, asStaff: true);

        using var response = await menu.Client.PostAsync(menu.ItemsOf(kitchen.Section), TestCity.Json(body), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"name":" "}""")]
    [InlineData("""{"position":10001}""")]
    public async Task A_wrong_change_is_refused(string body)
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var kitchen = await city.PrepareAsync();
        var menu = await OpenMenuAsync(city, kitchen, asStaff: true);

        using var section = await menu.Client.PatchAsync(
            menu.Section(kitchen.Section), TestCity.Json(body), Cancel);
        using var dish = await menu.Client.PatchAsync(menu.Item(kitchen.Dish), TestCity.Json(body), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, section.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, dish.StatusCode);
    }

    [Fact]
    public async Task An_unknown_restaurant_section_or_dish_is_not_found()
    {
        await using var city = await TestCity.CreateAsync(catalog);
        var unknown = Guid.NewGuid();
        var dish = new { name = "A", price = 1, isVegetarian = true };

        using var addSection = await city.Administrator.PostAsJsonAsync(
            $"{TestCity.Admin}/restaurants/{unknown}/menu-sections", new { name = "A" }, Cancel);
        using var changeSection = await city.Administrator.PatchAsJsonAsync(
            $"{TestCity.Admin}/menu-sections/{unknown}", new { name = "A" }, Cancel);
        using var addDish = await city.Administrator.PostAsJsonAsync(
            $"{TestCity.Admin}/menu-sections/{unknown}/items", dish, Cancel);
        using var remove = await city.Administrator.DeleteAsync($"{TestCity.Admin}/menu-items/{unknown}", Cancel);

        Assert.All(
            [addSection, changeSection, addDish, remove],
            response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
    }

    private static async Task<int> CreatedOfSixAsync(Menu menu, string path, object body)
    {
        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            using var response = await menu.Client.PostAsJsonAsync(path, body, Cancel);
            return response.StatusCode;
        }));
        Assert.All(answers, answer => Assert.Contains(answer, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));
        return answers.Count(answer => answer == HttpStatusCode.Created);
    }

    private static async Task<Menu> OpenMenuAsync(TestCity city, Kitchen kitchen, bool asStaff) => asStaff
        ? new Menu((await city.HireAsync(kitchen.Restaurant)).Client, TestCity.Own, $"{TestCity.Own}/menu-sections")
        : new Menu(
            city.Administrator, TestCity.Admin, $"{TestCity.Admin}/restaurants/{kitchen.Restaurant}/menu-sections");

    /// <summary>The menu requests of one caller.</summary>
    private sealed record Menu(HttpClient Client, string Root, string Sections)
    {
        public string Section(Guid id) => $"{Root}/menu-sections/{id}";

        public string ItemsOf(Guid section) => $"{Section(section)}/items";

        public string Item(Guid id) => $"{Root}/menu-items/{id}";

        public async Task<T> SentAsync<T>(string path, object body)
        {
            using var response = await Client.PostAsJsonAsync(path, body, Cancel);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
        }

        public async Task<T> ChangedAsync<T>(string path, object body)
        {
            using var response = await Client.PatchAsJsonAsync(path, body, Cancel);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
        }
    }
}
