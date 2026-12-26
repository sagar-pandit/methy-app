using System.Net;
using System.Net.Http.Json;
using Methi.Messaging.Contracts;
using Methi.Services.Ordering.Baskets;
using Methi.Services.Ordering.Orders;
using Methi.Services.Ordering.StaffOrders;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.IntegrationTests;

/// <summary>The restaurant's side of an order: the queue and the answers.</summary>
public sealed class StaffOrderTests(ContainerStack stack) : IAsyncLifetime
{
    private const string Vikram = "vikram";
    private const string Orders = "/api/v1/staff/orders";

    private OrderingApp _app = null!;
    private HttpClient _customer = null!;
    private HttpClient _staff = null!;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _app = await OrderingApp.StartAsync(stack);
        await _app.SaveAsync(SampleMenu.Add);
        await _app.SaveAsync(database =>
        {
            database.Add(Link(Vikram, SampleMenu.SpiceRoute));
            database.Add(Link("elsewhere", SampleMenu.NightKitchen));
            database.Add(new StaffCopy
            { UserId = "removed", RestaurantId = SampleMenu.SpiceRoute, IsActive = false, Version = 2 });
        });
        _customer = _app.CreateClient();
        _staff = Staff(Vikram);
    }

    public async ValueTask DisposeAsync()
    {
        _customer.Dispose();
        _staff.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task A_waiting_order_is_listed_with_what_the_kitchen_needs_and_no_more()
    {
        var id = await WaitingOrderAsync();

        var page = await _staff.GetFromJsonAsync<StaffOrderPage>(Orders, Cancel);
        var text = await _staff.GetStringAsync($"{Orders}/{id}", Cancel);

        var order = Assert.Single(page!.Items);
        Assert.Equal((id, "AwaitingRestaurant", 240m), (order.Id, order.Status, order.Total));
        Assert.Equal(OrderingApp.Now.AddMinutes(8), order.RespondBy);
        Assert.Equal("Dosa", Assert.Single(order.Items).Name);
        Assert.DoesNotContain("FC Road", text);
        Assert.DoesNotContain("9876543210", text);
    }

    [Fact]
    public async Task The_longest_waiting_order_comes_first_and_unpaid_orders_are_not_listed()
    {
        var first = await WaitingOrderAsync();
        _app.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = await WaitingOrderAsync();
        await _customer.PlaceOrderAsync();

        var page = await _staff.GetFromJsonAsync<StaffOrderPage>(Orders, Cancel);

        Assert.Equal([first, second], page!.Items.Select(order => order.Id));
    }

    [Theory]
    [InlineData("?status=PendingPayment")]
    [InlineData("?status=1")]
    [InlineData("?page=0")]
    public async Task A_wrong_filter_is_refused(string query)
    {
        using var response = await _staff.GetAsync(Orders + query, Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("nobody", "restaurant-staff")]
    [InlineData("removed", "restaurant-staff")]
    [InlineData(Vikram, "customer")]
    public async Task Without_the_role_and_an_active_link_everything_is_refused(string userId, string role)
    {
        var id = await WaitingOrderAsync();
        using var client = _app.CreateClient(TestTokens.Create(subject: userId, roles: [role]));

        using var list = await client.GetAsync(Orders, Cancel);
        using var one = await client.GetAsync($"{Orders}/{id}", Cancel);
        using var accept = await client.PostAsync($"{Orders}/{id}/accept", null, Cancel);

        Assert.All([list, one, accept], response => Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode));
    }

    [Theory]
    [InlineData("accept")]
    [InlineData("reject")]
    [InlineData("ready")]
    public async Task Another_restaurants_order_is_as_if_it_did_not_exist(string answer)
    {
        var id = await WaitingOrderAsync();
        using var other = Staff("elsewhere");

        using var one = await other.GetAsync($"{Orders}/{id}", Cancel);
        using var post = await other.PostAsync($"{Orders}/{id}/{answer}", null, Cancel);

        Assert.Equal(HttpStatusCode.NotFound, one.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        Assert.Empty((await other.GetFromJsonAsync<StaffOrderPage>(Orders, Cancel))!.Items);
    }

    [Fact]
    public async Task Accepting_asks_for_the_money_once_and_captured_money_starts_preparation()
    {
        var id = await WaitingOrderAsync();

        Assert.Equal("Capturing", await AnswerAsync(id, "accept"));
        Assert.Equal("Capturing", await AnswerAsync(id, "accept"));
        Assert.Equal(new CapturePayment(id), Assert.Single(await _app.QueuedAsync<CapturePayment>()));

        await _app.PublishAsync(new PaymentCaptured(id));
        await WaitForAsync(id, "Preparing");
        _app.Clock.Advance(TimeSpan.FromMinutes(20));
        await Task.Delay(TimeSpan.FromSeconds(2), Cancel);

        Assert.Equal("Preparing", await AnswerAsync(id, "accept"));
        Assert.Equal("Preparing", (await CustomerViewAsync(id)).Status);
        Assert.Single(await _app.QueuedAsync<OrderConfirmed>());
    }

    [Fact]
    public async Task Two_accepts_at_once_both_succeed_and_capture_once()
    {
        var id = await WaitingOrderAsync();

        var answers = await Task.WhenAll(AnswerAsync(id, "accept"), AnswerAsync(id, "accept"));

        Assert.All(answers, status => Assert.Equal("Capturing", status));
        Assert.Single(await _app.QueuedAsync<CapturePayment>());
    }

    [Fact]
    public async Task Of_accept_and_reject_at_once_exactly_one_wins()
    {
        var id = await WaitingOrderAsync();

        var responses = await Task.WhenAll(
            _staff.PostAsync($"{Orders}/{id}/accept", null, Cancel),
            _staff.PostAsync($"{Orders}/{id}/reject", null, Cancel));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
        var captures = (await _app.QueuedAsync<CapturePayment>()).Count;
        var voids = (await _app.QueuedAsync<VoidPayment>()).Count;
        Assert.Equal(1, captures + voids);
    }

    [Fact]
    public async Task An_answer_after_the_time_limit_is_refused()
    {
        var id = await WaitingOrderAsync();
        _app.Clock.Advance(TimeSpan.FromMinutes(8));

        using var response = await _staff.PostAsync($"{Orders}/{id}/accept", null, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("order-changed", await response.CodeAsync());
        Assert.Empty(await _app.QueuedAsync<CapturePayment>());
    }

    [Fact]
    public async Task Rejecting_releases_the_money_and_leaves_the_basket_alone()
    {
        var id = await WaitingOrderAsync();

        Assert.Equal("Cancelled", await AnswerAsync(id, "reject"));
        Assert.Equal("Cancelled", await AnswerAsync(id, "reject"));

        Assert.Equal(new VoidPayment(id), Assert.Single(await _app.QueuedAsync<VoidPayment>()));
        Assert.Equal("RestaurantRejected", (await CustomerViewAsync(id)).CancellationReason);
        Assert.Empty((await _customer.GetFromJsonAsync<BasketView>("/api/v1/basket", Cancel))!.Items);
        using var accept = await _staff.PostAsync($"{Orders}/{id}/accept", null, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, accept.StatusCode);
    }

    [Fact]
    public async Task An_accepted_order_cannot_be_rejected()
    {
        var id = await WaitingOrderAsync();
        await AnswerAsync(id, "accept");

        using var response = await _staff.PostAsync($"{Orders}/{id}/reject", null, Cancel);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task A_preparing_order_is_marked_ready_once()
    {
        var id = await WaitingOrderAsync();
        using (var tooSoon = await _staff.PostAsync($"{Orders}/{id}/ready", null, Cancel))
        {
            Assert.Equal(HttpStatusCode.Conflict, tooSoon.StatusCode);
        }

        await AnswerAsync(id, "accept");
        await _app.PublishAsync(new PaymentCaptured(id));
        await WaitForAsync(id, "Preparing");

        Assert.Equal("Ready", await AnswerAsync(id, "ready"));
        Assert.Equal("Ready", await AnswerAsync(id, "ready"));

        Assert.Equal(
            new OrderReady(id, SampleMenu.SpiceRoute), Assert.Single(await _app.QueuedAsync<OrderReady>()));
        var ready = await _staff.GetFromJsonAsync<StaffOrderPage>(Orders + "?status=Ready", Cancel);
        Assert.Equal(id, Assert.Single(ready!.Items).Id);
    }

    [Fact]
    public async Task A_failed_capture_cancels_releases_and_refills_the_basket()
    {
        var id = await WaitingOrderAsync();
        await AnswerAsync(id, "accept");

        await _app.PublishAsync(new CaptureFailed(id));
        await WaitForAsync(id, "Cancelled");

        Assert.Equal("PaymentCaptureFailed", (await CustomerViewAsync(id)).CancellationReason);
        Assert.Equal(new VoidPayment(id), Assert.Single(await _app.QueuedAsync<VoidPayment>()));
        Assert.Equal(240m, (await _customer.GetFromJsonAsync<BasketView>("/api/v1/basket", Cancel))!.Total);
        Assert.Equal("Cancelled", await AnswerAsync(id, "accept"));
    }

    [Fact]
    public async Task A_capture_overdue_after_five_minutes_cancels_nothing()
    {
        var id = await WaitingOrderAsync();
        await AnswerAsync(id, "accept");

        _app.Clock.Advance(TimeSpan.FromMinutes(5));
        await ContainerStack.EventuallyAsync(
            async () => await _app.QueryAsync(database =>
                database.Orders.AnyAsync(order => order.Id == id && order.DeadlineAt == null)),
            "the alert was raised");

        Assert.Equal("Capturing", (await CustomerViewAsync(id)).Status);
        await _app.PublishAsync(new PaymentCaptured(id));
        await WaitForAsync(id, "Preparing");
    }

    [Fact]
    public async Task An_inactive_restaurant_finishes_the_orders_it_already_has()
    {
        var id = await WaitingOrderAsync();
        await _app.QueryAsync(database => database.Restaurants
            .Where(restaurant => restaurant.Id == SampleMenu.SpiceRoute)
            .ExecuteUpdateAsync(set => set.SetProperty(restaurant => restaurant.IsActive, false), Cancel));

        Assert.Equal("Capturing", await AnswerAsync(id, "accept"));
    }

    [Fact]
    public async Task Staff_who_are_added_later_see_the_orders_already_waiting()
    {
        var id = await WaitingOrderAsync();
        await _app.PublishAsync(new StaffChanged("newcomer", SampleMenu.SpiceRoute, 1, true));
        using var newcomer = Staff("newcomer");

        await ContainerStack.EventuallyAsync(
            async () =>
            {
                using var response = await newcomer.GetAsync($"{Orders}/{id}", Cancel);
                return response.StatusCode == HttpStatusCode.OK;
            },
            "the newcomer sees the order");
    }

    private static StaffCopy Link(string userId, Guid restaurant) =>
        new() { UserId = userId, RestaurantId = restaurant, IsActive = true, Version = 1 };

    private HttpClient Staff(string userId) =>
        _app.CreateClient(TestTokens.Create(subject: userId, roles: ["restaurant-staff"]));

    private async Task<Guid> WaitingOrderAsync()
    {
        var id = await _customer.PlaceOrderAsync();
        await _app.PublishAsync(new PaymentAuthorised(id));
        await WaitForAsync(id, "AwaitingRestaurant");
        return id;
    }

    private async Task<string> AnswerAsync(Guid id, string answer)
    {
        using var response = await _staff.PostAsync($"{Orders}/{id}/{answer}", null, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<StaffOrder>(Cancel))!.Status;
    }

    private async Task<OrderDetails> CustomerViewAsync(Guid id) =>
        (await _customer.GetFromJsonAsync<OrderDetails>($"/api/v1/orders/{id}", Cancel))!;

    private Task WaitForAsync(Guid id, string status) => ContainerStack.EventuallyAsync(
        async () => (await CustomerViewAsync(id)).Status == status, $"the order is {status}");
}
