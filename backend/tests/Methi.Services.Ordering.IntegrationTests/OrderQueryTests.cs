using System.Net;
using System.Net.Http.Json;
using Methi.Services.Ordering.Orders;
using Methi.Tests;

namespace Methi.Services.Ordering.IntegrationTests;

public sealed class OrderQueryTests(ContainerStack stack) : IAsyncLifetime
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
    public async Task Orders_are_listed_newest_first_a_page_at_a_time()
    {
        var first = await _client.PlaceOrderAsync();
        _app.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = await _client.PlaceOrderAsync();
        _app.Clock.Advance(TimeSpan.FromMinutes(1));
        var third = await _client.PlaceOrderAsync();

        var page = await ListAsync("?pageSize=2");
        var rest = await ListAsync("?page=2&pageSize=2");

        Assert.Equal([third, second], page.Items.Select(order => order.Id));
        Assert.Equal([first], rest.Items.Select(order => order.Id));
        Assert.Equal((1, 2, 3), (page.Page, page.PageSize, page.TotalCount));
        Assert.Equal(("Spice Route", 240m), (page.Items[0].RestaurantName, page.Items[0].Total));
        Assert.Equal(20, (await ListAsync("")).PageSize);
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=51")]
    [InlineData("?page=abc")]
    public async Task A_page_outside_the_limits_is_refused(string query)
    {
        using var response = await _client.GetAsync($"/api/v1/orders{query}", Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task One_order_shows_its_items_address_and_state()
    {
        var id = await _client.PlaceOrderAsync();

        var order = (await _client.GetFromJsonAsync<OrderDetails>($"/api/v1/orders/{id}", Cancel))!;

        Assert.Equal("PendingPayment", order.Status);
        Assert.Equal("12 FC Road", order.Delivery.AddressLine);
        Assert.Null(order.CancellationReason);
        Assert.False(order.PaymentReleased);
    }

    [Fact]
    public async Task Another_customer_sees_neither_the_order_nor_its_place_in_the_list()
    {
        var id = await _client.PlaceOrderAsync();
        using var other = _app.CreateClient(TestTokens.Create(subject: "someone-else", roles: ["customer"]));

        using var response = await other.GetAsync($"/api/v1/orders/{id}", Cancel);
        var list = (await other.GetFromJsonAsync<OrderPage>("/api/v1/orders", Cancel))!;

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(list.Items);
        Assert.Equal(0, list.TotalCount);
    }

    [Fact]
    public async Task Only_customers_may_order_or_look()
    {
        using var driver = _app.CreateClient(TestTokens.Create(roles: ["driver"]));

        using var list = await driver.GetAsync("/api/v1/orders", Cancel);
        using var checkout = await driver.CheckOutAsync(Shopper.DosaTwice());

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, checkout.StatusCode);
    }

    private async Task<OrderPage> ListAsync(string query) =>
        (await _client.GetFromJsonAsync<OrderPage>($"/api/v1/orders{query}", Cancel))!;
}
