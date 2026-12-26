using System.Net;
using System.Net.Http.Json;
using Methi.Messaging.Contracts;
using Methi.Messaging.Rabbit;
using Methi.Services.Ordering.Baskets;
using Methi.Services.Ordering.Orders;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Methi.Services.Ordering.IntegrationTests;

public sealed class CheckoutTests(ContainerStack stack) : IAsyncLifetime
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
    public async Task An_order_is_accepted_and_the_payment_asked_for()
    {
        await _client.FillBasketAsync();

        using var response = await _client.CheckOutAsync(Shopper.DosaTwice());

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var accepted = (await response.Content.ReadFromJsonAsync<AcceptedOrder>(Cancel))!;
        Assert.Equal("PendingPayment", accepted.Status);
        Assert.Equal($"/api/v1/orders/{accepted.Id}", response.Headers.Location!.OriginalString);
        var command = await CommandAsync();
        Assert.Equal((accepted.Id, 240m, "tok_approve"), (command.OrderId, command.Amount, command.PaymentToken));
        Assert.Equal(OrderingApp.Now.AddMinutes(5), command.ExpiresAt);
    }

    [Fact]
    public async Task The_basket_is_emptied_and_the_delivery_details_remembered()
    {
        await _client.PlaceOrderAsync();

        var basket = (await _client.GetFromJsonAsync<BasketView>("/api/v1/basket", Cancel))!;

        Assert.Empty(basket.Items);
        Assert.Equal(new DeliveryDetails("12 FC Road", "Pune", "411004", "9876543210"), basket.DeliveryDetails);
    }

    [Fact]
    public async Task An_order_keeps_its_prices_when_the_menu_changes()
    {
        var id = await _client.PlaceOrderAsync();

        await _app.SaveAsync(database => database.MenuItems.Find(SampleMenu.Dosa)!.Price = 500m);

        var order = (await _client.GetFromJsonAsync<OrderDetails>($"/api/v1/orders/{id}", Cancel))!;
        Assert.Equal(240m, order.Total);
        Assert.Equal(new OrderItemDetails("Dosa", 120m, 2), Assert.Single(order.Items));
    }

    [Theory]
    [InlineData("", "Pune", "411004", "9876543210", "tok_approve")]
    [InlineData("12 FC Road", " ", "411004", "9876543210", "tok_approve")]
    [InlineData("12 FC Road", "Pune", "011004", "9876543210", "tok_approve")]
    [InlineData("12 FC Road", "Pune", "41100", "9876543210", "tok_approve")]
    [InlineData("12 FC Road", "Pune", "411004", "5876543210", "tok_approve")]
    [InlineData("12 FC Road", "Pune", "411004", "987654321", "tok_approve")]
    [InlineData("12 FC Road", "Pune", "411004", "9876543210", "4111111111111111")]
    public async Task Wrong_details_are_refused_and_nothing_is_ordered(
        string line, string city, string pincode, string phone, string token)
    {
        await _client.FillBasketAsync();
        var request = Shopper.DosaTwice(token: token) with
        {
            Delivery = new DeliveryRequest(line, city, pincode, phone),
        };

        using var response = await _client.CheckOutAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await _app.QueryAsync(database => database.Orders.CountAsync()));
    }

    [Fact]
    public async Task Too_long_an_address_and_too_many_of_an_item_are_refused()
    {
        await _client.FillBasketAsync();
        var request = Shopper.DosaTwice();

        using var longAddress = await _client.CheckOutAsync(request with
        {
            Delivery = request.Delivery with { AddressLine = new string('a', 201) },
        });
        using var tooMany = await _client.CheckOutAsync(
            request with { Items = [new CheckoutItem(SampleMenu.Dosa, 21, 120m)] });

        Assert.Equal(HttpStatusCode.BadRequest, longAddress.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
    }

    [Fact]
    public async Task The_key_header_is_required()
    {
        await _client.FillBasketAsync();

        using var response = await _client.PostAsJsonAsync("/api/v1/orders", Shopper.DosaTwice(), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_approved_payment_leaves_the_order_waiting_for_the_restaurant()
    {
        var id = await _client.PlaceOrderAsync();

        await _app.PublishAsync(new PaymentAuthorised(id));
        await _app.PublishAsync(new PaymentAuthorised(id));

        await WaitForStatusAsync(id, OrderStatus.AwaitingRestaurant);
        var order = await _app.QueryAsync(database => database.Orders.SingleAsync(Cancel));
        Assert.Equal(OrderingApp.Now.AddMinutes(8), order.DeadlineAt);
        Assert.Equal(new OrderAwaitingRestaurant(id, SampleMenu.SpiceRoute), Assert.Single(
            await _app.QueuedAsync<OrderAwaitingRestaurant>()));
    }

    // Read from the payment queue: the publisher empties the outbox row once the command is sent.
    private Task<AuthorisePayment> CommandAsync() =>
        Broker.ReceiveAsync<AuthorisePayment>(
            _app.Services.GetRequiredService<RabbitConnection>(), Topology.Payment);

    private Task WaitForStatusAsync(Guid id, OrderStatus status) => ContainerStack.EventuallyAsync(
        () => _app.QueryAsync(database => database.Orders.AnyAsync(order => order.Id == id && order.Status == status)),
        $"the order is {status}");
}
