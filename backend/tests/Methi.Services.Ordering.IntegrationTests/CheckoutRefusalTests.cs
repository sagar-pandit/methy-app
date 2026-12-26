using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Methi.Messaging.Contracts;
using Methi.Services.Ordering.Data;
using Methi.Services.Ordering.Orders;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Methi.Services.Ordering.IntegrationTests;

public sealed class CheckoutRefusalTests(ContainerStack stack) : IAsyncLifetime
{
    private OrderingApp _app = null!;
    private HttpClient _client = null!;
    private readonly BeforeReadingTheBasket _race = new();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _app = await OrderingApp.StartAsync(stack, services =>
            services.ConfigureDbContext<OrderingDbContext>(options => options.AddInterceptors(_race)));
        await _app.SaveAsync(SampleMenu.Add);
        _client = _app.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Without_a_basket_there_is_nothing_to_order()
    {
        using var response = await _client.CheckOutAsync(Shopper.DosaTwice());

        await AssertRefusedAsync(response, "basket-empty");
    }

    [Theory]
    [InlineData(1, "10000000-0000-0000-0000-000000000001")]
    [InlineData(2, "10000000-0000-0000-0000-000000000002")]
    public async Task A_request_that_differs_from_the_basket_is_refused(int inBasket, string restaurant)
    {
        await _client.FillBasketAsync(dosas: inBasket == 2 ? 2 : 3);

        using var response = await _client.CheckOutAsync(
            Shopper.DosaTwice() with { RestaurantId = new Guid(restaurant) });

        // One case has another quantity than the basket, the other another restaurant.
        await AssertRefusedAsync(response, "basket-changed");
    }

    [Theory]
    [InlineData("closed", "restaurant-closed")]
    [InlineData("gone", "restaurant-unavailable")]
    [InlineData("unknown", "menu-not-ready")]
    [InlineData("sold out", "item-unavailable")]
    [InlineData("removed", "item-unavailable")]
    [InlineData("dearer", "price-changed")]
    public async Task A_change_since_the_basket_was_filled_is_reported_and_the_basket_kept(
        string change, string code)
    {
        await _client.FillBasketAsync();
        if (change == "closed")
        {
            _app.Clock.Advance(TimeSpan.FromHours(10));
        }

        await _app.SaveAsync(database =>
        {
            var restaurant = database.Restaurants.Find(SampleMenu.SpiceRoute)!;
            var dosa = database.MenuItems.Find(SampleMenu.Dosa)!;
            restaurant.IsActive = change != "gone";
            if (change == "unknown")
            {
                database.Remove(restaurant);
            }

            dosa.IsAvailable = change != "sold out";
            dosa.IsActive = change != "removed";
            dosa.Price = change == "dearer" ? 130m : 120m;
        });

        using var response = await _client.CheckOutAsync(Shopper.DosaTwice());

        await AssertRefusedAsync(response, code);
        Assert.Equal(1, await _app.QueryAsync(database => database.Baskets.CountAsync()));
        Assert.Equal(0, await _app.QueryAsync(database => database.Orders.CountAsync()));
    }

    [Fact]
    public async Task A_price_change_says_the_old_and_the_new_price()
    {
        await _client.FillBasketAsync();
        await _app.SaveAsync(database => database.MenuItems.Find(SampleMenu.Dosa)!.Price = 130m);

        using var response = await _client.CheckOutAsync(Shopper.DosaTwice());

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancel));
        var item = Assert.Single(problem.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("Dosa", item.GetProperty("name").GetString());
        Assert.Equal(120m, item.GetProperty("oldPrice").GetDecimal());
        Assert.Equal(130m, item.GetProperty("newPrice").GetDecimal());

        using var confirmed = await _client.CheckOutAsync(Shopper.DosaTwice(price: 130m));
        Assert.Equal(HttpStatusCode.Accepted, confirmed.StatusCode);
    }

    [Fact]
    public async Task Another_delivery_city_is_refused_and_the_restaurants_city_is_named()
    {
        await _client.FillBasketAsync();
        var request = Shopper.DosaTwice();
        var elsewhere = request with { Delivery = request.Delivery with { City = "Mumbai" } };

        using var response = await _client.CheckOutAsync(elsewhere);

        await AssertRefusedAsync(response, "delivery-city-mismatch");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancel));
        Assert.Equal("Pune", problem.RootElement.GetProperty("city").GetString());
        Assert.Equal(1, await _app.QueryAsync(database => database.Baskets.CountAsync()));
        Assert.Equal(0, await _app.QueryAsync(database => database.Orders.CountAsync()));
        Assert.Empty(await _app.QueuedAsync<AuthorisePayment>());
    }

    [Fact]
    public async Task The_same_key_and_request_give_the_same_order()
    {
        await _client.FillBasketAsync();
        var key = Guid.NewGuid();

        using var first = await _client.CheckOutAsync(Shopper.DosaTwice(), key);
        using var again = await _client.CheckOutAsync(Shopper.DosaTwice(), key);

        Assert.Equal(HttpStatusCode.Accepted, again.StatusCode);
        Assert.Equal(await IdAsync(first), await IdAsync(again));
        await AssertOneOrderAsync();
    }

    [Fact]
    public async Task The_same_request_sent_many_times_at_once_makes_one_order()
    {
        await _client.FillBasketAsync();
        var key = Guid.NewGuid();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => _client.CheckOutAsync(Shopper.DosaTwice(), key)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Accepted, response.StatusCode));
        var ids = await Task.WhenAll(responses.Select(IdAsync));
        Assert.Single(ids.Distinct());
        await AssertOneOrderAsync();
    }

    [Fact]
    public async Task Different_keys_at_once_still_make_one_order_from_one_basket()
    {
        await _client.FillBasketAsync();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => _client.CheckOutAsync(Shopper.DosaTwice())));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Accepted);
        Assert.All(
            responses.Where(response => response.StatusCode != HttpStatusCode.Accepted),
            response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
        await AssertOneOrderAsync();
    }

    [Fact]
    public async Task A_copy_that_finds_the_basket_already_ordered_is_given_that_order()
    {
        await _client.FillBasketAsync();
        var key = Guid.NewGuid();
        HttpResponseMessage? first = null;
        // The copy sent first looks for its order, finds none, and only then does the other one finish.
        _race.Meanwhile = async () => first = await _client.CheckOutAsync(Shopper.DosaTwice(), key);

        using var overtaken = await _client.CheckOutAsync(Shopper.DosaTwice(), key);

        using var winner = first!;
        Assert.Equal(HttpStatusCode.Accepted, overtaken.StatusCode);
        Assert.Equal(await IdAsync(winner), await IdAsync(overtaken));
        await AssertOneOrderAsync();
    }

    [Fact]
    public async Task A_key_cannot_place_a_second_different_order()
    {
        await _client.FillBasketAsync();
        var key = Guid.NewGuid();
        using var first = await _client.CheckOutAsync(Shopper.DosaTwice(), key);
        await _client.FillBasketAsync(dosas: 2);

        using var reused = await _client.CheckOutAsync(Shopper.DosaTwice(token: "tok_decline"), key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, reused.StatusCode);
        Assert.Equal("key-reused", await reused.CodeAsync());
        await AssertOneOrderAsync();
    }

    private async Task AssertOneOrderAsync()
    {
        Assert.Equal(1, await _app.QueryAsync(database => database.Orders.CountAsync()));
        Assert.Equal(1, await _app.QueryAsync(database => database.Set<Messaging.Store.OutboxMessage>()
            .CountAsync(row => row.Type == nameof(AuthorisePayment))));
    }

    private static async Task<Guid> IdAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<AcceptedOrder>(Cancel))!.Id;

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(code, await response.CodeAsync());
    }

    /// <summary>Lets something else happen just before the basket is next read.</summary>
    private sealed class BeforeReadingTheBasket : DbCommandInterceptor
    {
        private Func<Task>? _meanwhile;

        public Func<Task> Meanwhile
        {
            set => _meanwhile = value;
        }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("[Baskets]", StringComparison.Ordinal)
                && Interlocked.Exchange(ref _meanwhile, null) is { } meanwhile)
            {
                await meanwhile();
            }

            return result;
        }
    }
}
