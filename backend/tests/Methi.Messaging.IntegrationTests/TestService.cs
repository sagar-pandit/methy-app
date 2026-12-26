using System.Text;
using System.Text.Json;
using Methi.Messaging;
using Methi.Messaging.Consuming;
using Methi.Messaging.Contracts;
using Methi.Messaging.Rabbit;
using Methi.Messaging.Store;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace Methi.Messaging.IntegrationTests;

public sealed record Ping(Guid Id, string Text) : IMessage
{
    // No queue is bound to this key.
    public static MessageRoute Route => new(MessageRoute.Events, "test.nobody");

    public IEnumerable<string> Problems() => string.IsNullOrEmpty(Text) ? ["Text is missing"] : [];
}

/// <summary>What the handler saw, and how it should behave.</summary>
public sealed class PingLog
{
    public int Calls;
    public int FailuresLeft;
    public int EarlyLeft;
}

public sealed class PingHandler(PingLog log, TestDbContext database) : IMessageHandler<Ping>
{
    public Task<HandleResult> HandleAsync(Ping message, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref log.Calls);
        if (log.EarlyLeft > 0)
        {
            log.EarlyLeft--;
            return Task.FromResult(HandleResult.RetryLater);
        }

        // Saved with the inbox row, or not at all.
        database.AddToOutbox(new VoidPayment(message.Id));
        if (log.FailuresLeft > 0)
        {
            log.FailuresLeft--;
            throw new InvalidOperationException("Not this time.");
        }

        return Task.FromResult(HandleResult.Done);
    }
}

public sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.AddOutbox();
        modelBuilder.AddInbox();
    }
}

/// <summary>A small service with an outbox and a consumer of the ordering queue.</summary>
public sealed class TestService : IAsyncDisposable
{
    private readonly IHost _host;

    private TestService(IHost host) => _host = host;

    public PingLog Log => _host.Services.GetRequiredService<PingLog>();
    public IHost Host => _host;

    public static async Task<TestService> StartAsync(
        Dictionary<string, string?> broker, string database, Action<PingLog>? behaviour = null, bool consume = true)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(broker);
        builder.Services.AddDbContext<TestDbContext>(
            options => options.UseSqlServer(database, sql => sql.EnableRetryOnFailure()));
        var log = new PingLog();
        behaviour?.Invoke(log);
        builder.Services.AddSingleton(log);
        var messaging = builder.AddMethiMessaging<TestDbContext>();
        if (consume)
        {
            messaging.Consume(Topology.Ordering).Handle<Ping, PingHandler>();
        }

        var host = builder.Build();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var schema = scope.ServiceProvider.GetRequiredService<TestDbContext>().Database;
            await ContainerStack.CreateDatabaseAsync(
                () => schema.EnsureCreatedAsync(TestContext.Current.CancellationToken));
        }

        await host.StartAsync(TestContext.Current.CancellationToken);
        return new TestService(host);
    }

    public async Task<T> QueryAsync<T>(Func<TestDbContext, Task<T>> query)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<TestDbContext>());
    }

    public async Task SaveAsync(Action<TestDbContext> change)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        change(database);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    public async Task<IChannel> ChannelAsync() =>
        await _host.Services.GetRequiredService<RabbitConnection>()
            .CreateChannelAsync(TestContext.Current.CancellationToken);

    /// <summary>Puts a message straight on the ordering queue.</summary>
    public async Task SendAsync(string body, Guid? messageId = null, string type = nameof(Ping))
    {
        await using var channel = await ChannelAsync();
        var properties = new BasicProperties { MessageId = (messageId ?? Guid.NewGuid()).ToString(), Type = type };
        await channel.BasicPublishAsync(
            "", Topology.Ordering, mandatory: true, properties, Encoding.UTF8.GetBytes(body),
            TestContext.Current.CancellationToken);
    }

    public Task SendAsync(Ping ping, Guid? messageId = null) =>
        SendAsync(JsonSerializer.Serialize(ping, MessageJson.Options), messageId);

    public async Task<uint> CountAsync(string queue)
    {
        await using var channel = await ChannelAsync();
        return await channel.MessageCountAsync(queue, TestContext.Current.CancellationToken);
    }

    public Task WaitForAsync(string queue, uint count) => ContainerStack.EventuallyAsync(
        async () => await CountAsync(queue) == count, $"{queue} holds {count} messages");

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }
}
