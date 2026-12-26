using System.Net;
using System.Net.Http.Json;

namespace Methi.Services.Catalog.IntegrationTests;

public class ListRestaurantsTests(CatalogFixture catalog)
{
    private const string Restaurants = "/api/v1/restaurants";

    [Fact]
    public async Task Open_restaurants_come_first_then_by_name()
    {
        var all = await GetAllPagesAsync();

        var expected = all.OrderByDescending(restaurant => restaurant.IsOpen)
            .ThenBy(restaurant => restaurant.Name, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(expected.Select(restaurant => restaurant.Name), all.Select(restaurant => restaurant.Name));
        Assert.Contains(all, restaurant => restaurant.IsOpen);
        Assert.Contains(all, restaurant => !restaurant.IsOpen);
    }

    [Theory]
    [InlineData("Dosa Corner", true)]
    [InlineData("Midnight Biryani House", true)]
    [InlineData("Office Lunch Box", true)]
    [InlineData("Night Owl Noodles", false)]
    [InlineData("Closed Kitchen", false)]
    public async Task The_status_follows_the_clock(string name, bool open)
    {
        var all = await GetAllPagesAsync();

        Assert.Equal(open, all.Single(restaurant => restaurant.Name == name).IsOpen);
    }

    [Fact]
    public async Task All_pages_together_list_each_active_restaurant_once()
    {
        var first = await GetPageAsync("");
        var all = await GetAllPagesAsync();

        Assert.Equal((1, 20, 50, 20), (first.Page, first.PageSize, first.TotalCount, first.Items.Count));
        Assert.Equal(50, all.Count);
        Assert.Equal(50, all.Select(restaurant => restaurant.Id).Distinct().Count());
        Assert.DoesNotContain(all, restaurant => restaurant.Name == "Shut Down Grill");
    }

    [Fact]
    public async Task A_page_past_the_end_is_empty()
    {
        var page = await GetPageAsync("?page=4");

        Assert.Empty(page.Items);
        Assert.Equal(50, page.TotalCount);
    }

    [Fact]
    public async Task The_page_size_can_be_chosen()
    {
        var page = await GetPageAsync("?pageSize=50");

        Assert.Equal(50, page.Items.Count);
    }

    [Fact]
    public async Task Loading_the_sample_data_again_adds_nothing()
    {
        var before = await catalog.CountRowsAsync();

        await catalog.LoadSampleDataAsync();

        Assert.Equal(before, await catalog.CountRowsAsync());
    }

    private async Task<List<Summary>> GetAllPagesAsync()
    {
        var all = new List<Summary>();
        for (var page = 1; page <= 3; page++)
        {
            all.AddRange((await GetPageAsync($"?page={page}")).Items);
        }

        return all;
    }

    private async Task<Listing> GetPageAsync(string query)
    {
        using var client = catalog.CreateClient();
        using var response = await client.GetAsync(Restaurants + query, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Listing>(TestContext.Current.CancellationToken))!;
    }

    private sealed record Summary(Guid Id, string Name, string Cuisine, bool IsOpen);

    private sealed record Listing(List<Summary> Items, int Page, int PageSize, int TotalCount);
}
