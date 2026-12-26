using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Methi.Services.Ordering.Baskets;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.IntegrationTests;

public sealed class BasketTests(ContainerStack stack) : IAsyncLifetime
{
    private OrderingApp _app = null!;
    private HttpClient _client = null!;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _app = await OrderingApp.StartAsync(stack);
        await _app.SaveAsync(SampleMenu.Add);
        _client = _app.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task A_new_customer_has_an_empty_basket()
    {
        var basket = await GetAsync(_client);

        Assert.Null(basket.RestaurantId);
        Assert.Empty(basket.Items);
        Assert.Equal(0, basket.Total);
        Assert.Null(basket.DeliveryDetails);
    }

    [Fact]
    public async Task Items_are_added_changed_and_removed()
    {
        await PutAsync(SampleMenu.Dosa, 1);
        await PutAsync(SampleMenu.Idli, 2);
        await PutAsync(SampleMenu.Dosa, 3);

        var basket = await GetAsync(_client);
        Assert.Equal("Spice Route", basket.RestaurantName);
        Assert.True(basket.IsOpen);
        Assert.Equal([SampleMenu.Dosa, SampleMenu.Idli], basket.Items.Select(item => item.ItemId));
        Assert.Equal(481m, basket.Total);
        Assert.All(basket.Items, item => Assert.Equal("available", item.Status));

        using var removed = await _client.DeleteAsync(Item(SampleMenu.Dosa), Cancel);
        Assert.Equal(121m, (await ReadAsync(removed)).Total);
        using var emptied = await _client.DeleteAsync(Item(SampleMenu.Idli), Cancel);
        Assert.Null((await ReadAsync(emptied)).RestaurantId);
        using var again = await _client.DeleteAsync(Item(SampleMenu.Idli), Cancel);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public async Task A_quantity_outside_1_to_20_is_refused(int quantity)
    {
        using var response = await SendAsync(SampleMenu.Dosa, quantity);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_basket_holds_at_most_50_items()
    {
        await PutAsync(SampleMenu.Dosa, 20);
        await PutAsync(SampleMenu.Idli, 20);
        await _app.SaveAsync(database => database.Add(new MenuCopy.CopiedMenuItem
        {
            Id = Extra,
            RestaurantId = SampleMenu.SpiceRoute,
            Version = 1,
            Name = "Extra",
            Price = 10m,
            IsAvailable = true,
            IsActive = true,
        }));

        using var tooMany = await SendAsync(Extra, 11);
        await PutAsync(Extra, 10);

        await AssertRefusedAsync(tooMany, "basket-full");
    }

    [Fact]
    public async Task Another_restaurant_needs_confirmation()
    {
        await PutAsync(SampleMenu.Dosa, 1);

        using var asked = await SendAsync(SampleMenu.Biryani, 1);
        await AssertRefusedAsync(asked, "other-restaurant");
        Assert.Equal(SampleMenu.SpiceRoute, (await GetAsync(_client)).RestaurantId);

        using var replaced = await SendAsync(SampleMenu.Biryani, 1, replace: true);
        var basket = await ReadAsync(replaced);
        Assert.Equal(SampleMenu.NightKitchen, basket.RestaurantId);
        Assert.Equal(SampleMenu.Biryani, Assert.Single(basket.Items).ItemId);
        // Items can be added while the restaurant is closed.
        Assert.False(basket.IsOpen);
    }

    [Fact]
    public async Task Items_that_are_not_for_sale_are_refused()
    {
        using var soldOut = await SendAsync(SampleMenu.SoldOut, 1);
        using var removed = await SendAsync(SampleMenu.Removed, 1);
        using var unknown = await SendAsync(Guid.NewGuid(), 1);

        await AssertRefusedAsync(soldOut, "item-unavailable");
        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task An_item_that_stops_being_sold_stays_and_is_marked()
    {
        await PutAsync(SampleMenu.Dosa, 1);
        await PutAsync(SampleMenu.Idli, 1);

        await _app.SaveAsync(database =>
        {
            database.MenuItems.Find(SampleMenu.Dosa)!.IsAvailable = false;
            database.MenuItems.Find(SampleMenu.Idli)!.IsActive = false;
        });

        var basket = await GetAsync(_client);
        Assert.Equal(["unavailable", "removed"], basket.Items.Select(item => item.Status));
    }

    [Fact]
    public async Task Each_customer_sees_only_their_own_basket()
    {
        await PutAsync(SampleMenu.Dosa, 1);
        using var other = _app.CreateClient(TestTokens.Create(subject: "someone-else", roles: ["customer"]));

        Assert.Empty((await GetAsync(other)).Items);
        using var removal = await other.DeleteAsync(Item(SampleMenu.Dosa), Cancel);

        Assert.Single((await GetAsync(_client)).Items);
        Assert.Equal(1, await _app.QueryAsync(database => database.Baskets.CountAsync()));
    }

    [Theory]
    [InlineData("driver", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_customers_have_a_basket(string? role, HttpStatusCode expected)
    {
        using var client = _app.CreateClient(role is null ? "not-a-token" : TestTokens.Create(roles: [role]));

        using var response = await client.GetAsync("/api/v1/basket", Cancel);

        Assert.Equal(expected, response.StatusCode);
    }

    private static readonly Guid Extra = Guid.NewGuid();

    private static string Item(Guid id) => $"/api/v1/basket/items/{id}";

    private Task<HttpResponseMessage> SendAsync(Guid item, int quantity, bool replace = false) =>
        _client.PutAsJsonAsync(Item(item), new { quantity, replaceBasket = replace }, Cancel);

    private async Task PutAsync(Guid item, int quantity)
    {
        using var response = await SendAsync(item, quantity);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<BasketView> GetAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<BasketView>("/api/v1/basket", Cancel))!;

    private static async Task<BasketView> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BasketView>(Cancel))!;
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancel));
        Assert.Equal(code, problem.RootElement.GetProperty("code").GetString());
    }
}
