extern alias PaymentApp;

using System.Globalization;
using System.Net;
using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;
using Testcontainers.RabbitMq;
using PaymentStatus = PaymentApp::Methi.Services.Payment.Payments.PaymentStatus;

namespace Methi.Saga.IntegrationTests;

/// <summary>Nothing is lost or done twice when a part of the system stops.</summary>
public class FailureTests(ContainerStack stack)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_order_placed_while_the_broker_is_down_is_paid_when_it_is_back()
    {
        // A broker of its own, because it is stopped.
        await using var broker = new RabbitMqBuilder("rabbitmq:4-management")
            .WithUsername("methi")
            .WithPassword("methi-tests")
            .Build();
        await broker.StartAsync(Cancel);
        await using var shop = await Shop.CreateAsync(stack, new Dictionary<string, string?>
        {
            ["RabbitMQ:Host"] = broker.Hostname,
            ["RabbitMQ:Port"] = broker.GetMappedPublicPort(5672).ToString(CultureInfo.InvariantCulture),
            ["RabbitMQ:VirtualHost"] = "/",
            ["RabbitMQ:Username"] = "methi",
            ["RabbitMQ:Password"] = "methi-tests",
        });
        shop.StartOrdering();
        shop.StartPayment();
        await shop.AnnounceMenuAsync();
        await broker.ExecAsync(["rabbitmqctl", "stop_app"], Cancel);

        var order = await shop.PlaceOrderAsync();
        Assert.Equal("PendingPayment", (await shop.GetOrderAsync(order)).Status);
        await broker.ExecAsync(["rabbitmqctl", "start_app"], Cancel);

        await shop.WaitForOrderAsync(order, "AwaitingRestaurant");
    }

    [Fact]
    public async Task An_order_waits_until_Payment_is_running()
    {
        await using var shop = await Shop.CreateAsync(stack);
        shop.StartOrdering();
        await shop.AnnounceMenuAsync();
        var order = await shop.PlaceOrderAsync();
        Assert.Equal("PendingPayment", (await shop.GetOrderAsync(order)).Status);

        shop.StartPayment();

        await shop.WaitForOrderAsync(order, "AwaitingRestaurant");
    }

    [Fact]
    public async Task Every_message_delivered_twice_changes_nothing_the_second_time()
    {
        await using var shop = await Shop.OpenAsync(stack);
        await using var wiretap = await Wiretap.AttachAsync(await shop.ChannelAsync());
        var paid = await shop.PlaceOrderAsync();
        await shop.WaitForOrderAsync(paid, "AwaitingRestaurant");
        var declined = await shop.PlaceOrderAsync("tok_decline");
        await shop.WaitForOrderAsync(declined, "Cancelled");
        // An order changes before the news of it is sent.
        await WaitUntilSentAsync(shop);
        var before = await CountAsync(shop);

        var replayed = await wiretap.ReplayAsync();

        // Queues are read in order: once a later order is through, the copies have been read.
        var later = await shop.PlaceOrderAsync();
        await shop.WaitForOrderAsync(later, "AwaitingRestaurant");
        await WaitUntilSentAsync(shop);
        Assert.Equal(6, replayed);
        var after = await CountAsync(shop);
        Assert.Equal(before with
        {
            Orders = before.Orders + 1,
            Payments = before.Payments + 1,
            Authorisations = before.Authorisations + 1,
            FromOrdering = before.FromOrdering + 2,
            FromPayment = before.FromPayment + 1,
        }, after);
        Assert.Equal("AwaitingRestaurant", (await shop.GetOrderAsync(paid)).Status);
    }

    [Fact]
    public async Task Two_copies_of_each_service_do_each_thing_once()
    {
        await using var shop = await Shop.OpenAsync(stack);
        shop.StartOrdering();
        shop.StartPayment();
        var orders = new List<Guid>();

        for (var i = 0; i < 6; i++)
        {
            orders.Add(await shop.PlaceOrderAsync());
        }

        foreach (var order in orders)
        {
            await shop.WaitForOrderAsync(order, "AwaitingRestaurant");
        }

        var counts = await CountAsync(shop);
        Assert.Equal((6, 6, 6), (counts.Orders, counts.Payments, counts.Authorisations));
        // Each order: one command and one announcement from Ordering, one answer from Payment.
        Assert.Equal((12, 6), (counts.FromOrdering, counts.FromPayment));
    }

    [Fact]
    public async Task Waiting_orders_are_finished_after_Ordering_is_restarted()
    {
        await using var shop = await Shop.CreateAsync(stack);
        shop.StartOrdering();
        await shop.AnnounceMenuAsync();
        var order = await shop.PlaceOrderAsync();
        await ContainerStack.EventuallyAsync(() => OrderingHasSentAsync(shop), "the command is sent");
        await shop.StopOrderingAsync();

        shop.StartPayment();
        await ContainerStack.EventuallyAsync(
            () => shop.PaymentAsync(database =>
                database.Payments.AnyAsync(row => row.Status == PaymentStatus.Authorised)),
            "the money is held");
        shop.StartOrdering();
        await shop.WaitForOrderAsync(order, "AwaitingRestaurant");

        await shop.StopOrderingAsync();
        shop.Clock.Advance(TimeSpan.FromMinutes(8));
        shop.StartOrdering();

        await shop.WaitForOrderAsync(order, "Cancelled");
        await ContainerStack.EventuallyAsync(
            async () => (await shop.GetOrderAsync(order)).PaymentReleased, "the money is released");
    }

    [Fact]
    public async Task A_refused_capture_cancels_the_order_and_releases_the_money()
    {
        await using var shop = await Shop.OpenAsync(stack);
        await shop.AnnounceStaffAsync();
        var order = await shop.PlaceOrderAsync("tok_capture_fail");
        await shop.WaitForOrderAsync(order, "AwaitingRestaurant");

        Assert.Equal(HttpStatusCode.OK, await shop.AnswerAsync(order, "accept"));

        await shop.WaitForOrderAsync(order, "Cancelled");
        Assert.Equal("PaymentCaptureFailed", (await shop.GetOrderAsync(order)).CancellationReason);
        await ContainerStack.EventuallyAsync(
            async () => (await shop.GetOrderAsync(order)).PaymentReleased, "the money is released");
    }

    [Fact]
    public async Task An_accept_made_while_Payment_is_stopped_is_captured_when_it_is_back()
    {
        await using var shop = await Shop.OpenAsync(stack);
        await shop.AnnounceStaffAsync();
        var order = await shop.PlaceOrderAsync();
        await shop.WaitForOrderAsync(order, "AwaitingRestaurant");
        await shop.StopPaymentAsync();

        Assert.Equal(HttpStatusCode.OK, await shop.AnswerAsync(order, "accept"));
        Assert.Equal("Capturing", (await shop.GetOrderAsync(order)).Status);
        shop.StartPayment();

        await shop.WaitForOrderAsync(order, "Preparing");
    }

    private static Task<bool> OrderingHasSentAsync(Shop shop) => shop.OrderingAsync(async database =>
        !await database.Set<OutboxMessage>().AnyAsync(row => row.SentAt == null));

    private static Task WaitUntilSentAsync(Shop shop) => ContainerStack.EventuallyAsync(
        async () => await OrderingHasSentAsync(shop) && await shop.PaymentAsync(async database =>
            !await database.Set<OutboxMessage>().AnyAsync(row => row.SentAt == null)),
        "everything is sent");

    private sealed record Counts(int Orders, int Payments, int Authorisations, int FromOrdering, int FromPayment);

    // Menu news comes from Catalog, which is not here, so every outbox row is about an order.
    private static async Task<Counts> CountAsync(Shop shop)
    {
        var (orders, fromOrdering) = await shop.OrderingAsync(async database => (
            await database.Orders.CountAsync(),
            await database.Set<OutboxMessage>().CountAsync()));
        var (payments, authorisations, fromPayment) = await shop.PaymentAsync(async database => (
            await database.Payments.CountAsync(),
            await database.ProviderAuthorisations.CountAsync(),
            await database.Set<OutboxMessage>().CountAsync()));
        return new Counts(orders, payments, authorisations, fromOrdering, fromPayment);
    }
}
