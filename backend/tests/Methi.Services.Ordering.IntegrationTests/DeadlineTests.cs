using System.Net.Http.Json;
using Methi.Messaging.Contracts;
using Methi.Services.Ordering.Baskets;
using Methi.Services.Ordering.Orders;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.IntegrationTests;

public sealed class DeadlineTests(ContainerStack stack) : IAsyncLifetime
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
    public async Task A_payment_without_an_answer_is_cancelled_after_five_minutes()
    {
        var id = await _client.PlaceOrderAsync();
        _app.Clock.Advance(TimeSpan.FromMinutes(4));
        await Task.Delay(TimeSpan.FromSeconds(2), Cancel);
        Assert.Equal("PendingPayment", (await OrderAsync(id)).Status);

        _app.Clock.Advance(TimeSpan.FromMinutes(1));

        await AssertCancelledAsync(id, "PaymentTimedOut");
        await AssertReleaseAskedAsync(id);
        Assert.Equal(2, Assert.Single((await BasketAsync()).Items).Quantity);
    }

    [Fact]
    public async Task A_restaurant_that_does_not_respond_is_given_eight_minutes()
    {
        var id = await _client.PlaceOrderAsync();
        await _app.PublishAsync(new PaymentAuthorised(id));
        await WaitForAsync(id, "AwaitingRestaurant");

        _app.Clock.Advance(TimeSpan.FromMinutes(8));

        await AssertCancelledAsync(id, "RestaurantDidNotRespond");
        await AssertReleaseAskedAsync(id);
        // The order was paid for, so the basket is not filled again.
        Assert.Empty((await BasketAsync()).Items);
    }

    [Fact]
    public async Task A_declined_payment_cancels_at_once_and_releases_nothing()
    {
        var id = await _client.PlaceOrderAsync();

        await _app.PublishAsync(new PaymentDeclined(id));

        await AssertCancelledAsync(id, "PaymentDeclined");
        Assert.Empty(await _app.QueuedAsync<VoidPayment>());
        Assert.Equal(240m, (await BasketAsync()).Total);
    }

    [Fact]
    public async Task A_new_basket_is_left_alone()
    {
        var id = await _client.PlaceOrderAsync();
        await _client.FillBasketAsync(dosas: 7);

        await _app.PublishAsync(new PaymentDeclined(id));

        await AssertCancelledAsync(id, "PaymentDeclined");
        Assert.Equal(7, Assert.Single((await BasketAsync()).Items).Quantity);
    }

    [Fact]
    public async Task An_approval_after_the_time_limit_asks_for_the_money_back()
    {
        var id = await _client.PlaceOrderAsync();
        _app.Clock.Advance(TimeSpan.FromMinutes(5));
        await AssertCancelledAsync(id, "PaymentTimedOut");

        await _app.PublishAsync(new PaymentAuthorised(id));

        await ContainerStack.EventuallyAsync(
            async () => (await _app.QueuedAsync<VoidPayment>()).Count == 2, "the release is asked for again");
        Assert.Equal("Cancelled", (await OrderAsync(id)).Status);

        await _app.PublishAsync(new PaymentVoided(id));
        await ContainerStack.EventuallyAsync(
            async () => (await OrderAsync(id)).PaymentReleased, "the release is recorded");
    }

    private async Task<OrderDetails> OrderAsync(Guid id) =>
        (await _client.GetFromJsonAsync<OrderDetails>($"/api/v1/orders/{id}", Cancel))!;

    private async Task<BasketView> BasketAsync() =>
        (await _client.GetFromJsonAsync<BasketView>("/api/v1/basket", Cancel))!;

    private Task WaitForAsync(Guid id, string status) => ContainerStack.EventuallyAsync(
        async () => (await OrderAsync(id)).Status == status, $"the order is {status}");

    private async Task AssertCancelledAsync(Guid id, string reason)
    {
        await WaitForAsync(id, "Cancelled");
        Assert.Equal(reason, (await OrderAsync(id)).CancellationReason);
        Assert.Equal(
            new OrderCancelled(id, SampleMenu.SpiceRoute, reason),
            Assert.Single(await _app.QueuedAsync<OrderCancelled>()));
    }

    private async Task AssertReleaseAskedAsync(Guid id) =>
        Assert.Equal(new VoidPayment(id), Assert.Single(await _app.QueuedAsync<VoidPayment>()));
}
