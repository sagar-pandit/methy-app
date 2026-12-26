using System.Net;
using System.Net.Http.Json;

namespace Methi.Services.Catalog.IntegrationTests;

public class CityBrowsingTests(CatalogFixture catalog)
{
    private const string Restaurants = "/api/v2/restaurants";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cities_are_listed_by_name()
    {
        var cities = await CitiesAsync();

        Assert.Equal(
            [
                "Ahmedabad", "Bengaluru", "Chennai", "Delhi", "Hyderabad", "Jaipur", "Kochi", "Kolkata",
                "Lucknow", "Mumbai", "Pune",
            ],
            cities.Select(city => city.Name));
    }

    [Fact]
    public async Task The_cities_together_list_each_active_restaurant_once()
    {
        var all = new List<Summary>();
        foreach (var city in await CitiesAsync())
        {
            all.AddRange((await PageAsync($"?cityId={city.Id}&pageSize=50")).Items);
        }

        Assert.Equal(50, all.Count);
        Assert.Equal(50, all.Select(restaurant => restaurant.Id).Distinct().Count());
    }

    [Fact]
    public async Task A_city_lists_only_its_restaurants_open_ones_first_then_by_name()
    {
        var pune = (await CitiesAsync()).Single(city => city.Name == "Pune");

        var page = await PageAsync($"?cityId={pune.Id}");

        Assert.Contains(page.Items, restaurant => restaurant.Name == "Pizza Piazza");
        Assert.DoesNotContain(page.Items, restaurant => restaurant.Name == "Dosa Corner");
        Assert.Equal(
            page.Items.OrderByDescending(restaurant => restaurant.IsOpen).ThenBy(restaurant => restaurant.Name),
            page.Items);
        Assert.Equal(page.Items.Count, page.TotalCount);
    }

    [Fact]
    public async Task A_page_past_the_end_is_empty()
    {
        var pune = (await CitiesAsync()).Single(city => city.Name == "Pune");

        var page = await PageAsync($"?cityId={pune.Id}&page=9");

        Assert.Empty(page.Items);
        Assert.NotEqual(0, page.TotalCount);
    }

    [Theory]
    [InlineData("", HttpStatusCode.BadRequest)]
    [InlineData("?cityId=pune", HttpStatusCode.BadRequest)]
    [InlineData("?cityId=40000000-0000-0000-0000-000000000999", HttpStatusCode.NotFound)]
    public async Task A_wrong_city_is_refused(string query, HttpStatusCode expected)
    {
        using var client = catalog.CreateClient();

        using var response = await client.GetAsync(Restaurants + query, Cancel);

        Assert.Equal(expected, response.StatusCode);
    }

    private async Task<List<City>> CitiesAsync()
    {
        using var client = catalog.CreateClient();
        return (await client.GetFromJsonAsync<Cities>("/api/v1/cities", Cancel))!.Items;
    }

    private async Task<Listing> PageAsync(string query)
    {
        using var client = catalog.CreateClient();
        return (await client.GetFromJsonAsync<Listing>(Restaurants + query, Cancel))!;
    }

    private sealed record City(Guid Id, string Name);

    private sealed record Cities(List<City> Items);

    private sealed record Summary(Guid Id, string Name, string Cuisine, bool IsOpen);

    private sealed record Listing(List<Summary> Items, int Page, int PageSize, int TotalCount);
}
