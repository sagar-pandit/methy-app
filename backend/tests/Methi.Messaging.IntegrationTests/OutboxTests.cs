using Methi.Messaging.Contracts;
using Methi.Messaging.Rabbit;
using Methi.Messaging.Store;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;

namespace Methi.Messaging.IntegrationTests;

public class OutboxTests(ContainerStack stack)
{
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_saved_message_is_sent_and_marked()
    {
        await using var service = await StartAsync();
        var order = Guid.NewGuid();

        await service.SaveAsync(database => database.AddToOutbox(new VoidPayment(order)));

        await service.WaitForAsync(Topology.Payment, 1);
        await using var channel = await service.ChannelAsync();
        var received = await channel.BasicGetAsync(Topology.Payment, autoAck: true, Token);
        Assert.Equal(nameof(VoidPayment), received!.BasicProperties.Type);
        Assert.Contains(order.ToString(), System.Text.Encoding.UTF8.GetString(received.Body.Span));
        await SentAsync(service);
    }

    [Fact]
    public async Task The_payment_reference_is_cleared_once_sent()
    {
        await using var service = await StartAsync();

        await service.SaveAsync(database => database.AddToOutbox(
            new AuthorisePayment(Guid.NewGuid(), 120, "tok_approve", DateTimeOffset.UtcNow.AddMinutes(5))));

        await SentAsync(service);
        Assert.Equal("", await service.QueryAsync(db => db.Set<OutboxMessage>().Select(row => row.Payload).SingleAsync(Token)));
    }

    [Fact]
    public async Task A_message_waits_while_the_broker_is_down()
    {
        var database = stack.NewDatabase();
        var broker = await stack.NewBrokerAsync();
        var unreachable = new Dictionary<string, string?>(broker) { ["RabbitMQ:Port"] = "1" };
        await using (var cutOff = await TestService.StartAsync(unreachable, database, consume: false))
        {
            await cutOff.SaveAsync(db => db.AddToOutbox(new VoidPayment(Guid.NewGuid())));
            await Task.Delay(1000, Token);
            Assert.Equal(1, await cutOff.QueryAsync(db => db.Set<OutboxMessage>().CountAsync(row => row.SentAt == null, Token)));
        }

        await using var back = await TestService.StartAsync(broker, database, consume: false);

        await back.WaitForAsync(Topology.Payment, 1);
        await SentAsync(back);
    }

    [Fact]
    public async Task A_message_no_queue_takes_stays_unsent_until_one_does()
    {
        await using var service = await StartAsync();
        await service.SaveAsync(database => database.AddToOutbox(new Ping(Guid.NewGuid(), "hello")));
        await Task.Delay(1000, Token);
        Assert.Equal(1, await service.QueryAsync(db => db.Set<OutboxMessage>().CountAsync(row => row.SentAt == null, Token)));

        await using var channel = await service.ChannelAsync();
        await channel.QueueDeclareAsync("test.later", durable: true, exclusive: false, autoDelete: false, cancellationToken: Token);
        await channel.QueueBindAsync("test.later", MessageRoute.Events, "test.nobody", cancellationToken: Token);

        await service.WaitForAsync("test.later", 1);
        await SentAsync(service);
    }

    [Fact]
    public async Task Every_new_message_has_a_queue_that_takes_it()
    {
        await using var service = await StartAsync();
        var order = Guid.NewGuid();
        var restaurant = Guid.NewGuid();

        await service.SaveAsync(database =>
        {
            database.AddToOutbox(new StaffChanged("vikram", restaurant, 1, true));
            database.AddToOutbox(new CapturePayment(order));
            database.AddToOutbox(new PaymentCaptured(order));
            database.AddToOutbox(new CaptureFailed(order));
            database.AddToOutbox(new OrderConfirmed(order, restaurant));
            database.AddToOutbox(new OrderReady(order, restaurant));
        });

        await SentAsync(service);
    }

    private async Task<TestService> StartAsync() =>
        await TestService.StartAsync(await stack.NewBrokerAsync(), stack.NewDatabase(), consume: false);

    private static Task SentAsync(TestService service) => ContainerStack.EventuallyAsync(
        async () => await service.QueryAsync(db => db.Set<OutboxMessage>().AllAsync(row => row.SentAt != null, Token)),
        "every row is marked sent");
}
