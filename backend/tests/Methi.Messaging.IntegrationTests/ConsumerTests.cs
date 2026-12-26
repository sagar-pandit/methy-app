using Methi.Messaging.Rabbit;
using Methi.Messaging.Store;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;

namespace Methi.Messaging.IntegrationTests;

public class ConsumerTests(ContainerStack stack)
{
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;
    private static readonly string Dead = Topology.DeadLetterQueue(Topology.Ordering);

    [Fact]
    public async Task A_repeated_message_is_handled_once()
    {
        await using var service = await StartAsync();
        var id = Guid.NewGuid();
        var ping = new Ping(Guid.NewGuid(), "hello");

        await service.SendAsync(ping, id);
        await service.SendAsync(ping, id);
        await service.SendAsync(new Ping(Guid.NewGuid(), "next"));

        await HandledAsync(service, 2);
        Assert.Equal(2, service.Log.Calls);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(0, 2)]
    public async Task A_failing_or_early_message_is_tried_again(int failures, int early)
    {
        await using var service = await StartAsync(log =>
        {
            log.FailuresLeft = failures;
            log.EarlyLeft = early;
        });

        await service.SendAsync(new Ping(Guid.NewGuid(), "hello"));

        await HandledAsync(service, 1);
        Assert.Equal(3, service.Log.Calls);
        // What the failed attempts changed was never saved: only the successful one wrote to the outbox.
        Assert.Equal(1, await service.QueryAsync(db => db.Set<OutboxMessage>().CountAsync(Token)));
    }

    [Fact]
    public async Task A_message_that_keeps_failing_is_set_aside_and_can_be_replayed()
    {
        await using var service = await StartAsync(log => log.FailuresLeft = 10);

        await service.SendAsync(new Ping(Guid.NewGuid(), "hello"));

        await service.WaitForAsync(Dead, 1);
        // The first try and nine retries.
        Assert.Equal(10, service.Log.Calls);

        Assert.Equal(1, await service.Host.ReplayDeadLettersAsync(Token));

        await HandledAsync(service, 1);
        Assert.Equal(0u, await service.CountAsync(Dead));
    }

    [Theory]
    [InlineData("not json", "Ping")]
    [InlineData("""{"id":"10000000-0000-0000-0000-000000000001"}""", "Ping")]
    [InlineData("""{"id":"10000000-0000-0000-0000-000000000001","text":""}""", "Ping")]
    [InlineData("{}", "SomethingElse")]
    public async Task A_message_that_cannot_be_handled_is_set_aside_at_once(string body, string type)
    {
        await using var service = await StartAsync();

        await service.SendAsync(body, type: type);

        await service.WaitForAsync(Dead, 1);
        Assert.Equal(0, service.Log.Calls);
    }

    private async Task<TestService> StartAsync(Action<PingLog>? behaviour = null) =>
        await TestService.StartAsync(await stack.NewBrokerAsync(), stack.NewDatabase(), behaviour);

    private static Task HandledAsync(TestService service, int count) => ContainerStack.EventuallyAsync(
        async () => await service.QueryAsync(db => db.Set<InboxMessage>().CountAsync(Token)) == count,
        $"{count} messages are handled");
}
