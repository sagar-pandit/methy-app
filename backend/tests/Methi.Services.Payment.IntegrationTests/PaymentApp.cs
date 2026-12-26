using System.Text.Json;
using Methi.Messaging.Contracts;
using Methi.Messaging.Rabbit;
using Methi.Messaging.Store;
using Methi.Services.Payment.Data;
using Methi.Services.Payment.Payments;
using Methi.Tests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Methi.Services.Payment.IntegrationTests;

/// <summary>Payment with a database and a virtual host of its own, and a clock that the test moves.</summary>
public sealed class PaymentApp : IAsyncDisposable
{
    public static readonly DateTimeOffset Now = new(2026, 12, 23, 13, 0, 0, TimeSpan.FromHours(5.5));

    private readonly WebApplicationFactory<Program> _factory;

    private PaymentApp(WebApplicationFactory<Program> factory) => _factory = factory;

    public FakeTimeProvider Clock { get; } = new(Now);
    public RecordedLogs Logs { get; } = new();
    public IServiceProvider Services => _factory.Services;

    public static async Task<PaymentApp> StartAsync(
        ContainerStack stack, Action<IServiceCollection>? configure = null)
    {
        var settings = await stack.NewBrokerAsync();
        var connectionString = stack.NewDatabase();
        settings["ConnectionStrings:Default"] = connectionString;
        settings["Payment:Poll"] = "00:00:00.100";
        settings["Payment:ProviderTimeout"] = "00:00:00.500";
        await MigrateAsync(connectionString);

        PaymentApp? app = null;
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                services.Replace(ServiceDescriptor.Singleton<TimeProvider>(_ => app!.Clock));
                services.AddSingleton<ILoggerProvider>(_ => app!.Logs);
                configure?.Invoke(services);
            });
        });
        app = new PaymentApp(factory);
        _ = factory.Services;
        return app;
    }

    public async Task PublishAsync<TMessage>(TMessage message)
        where TMessage : IMessage =>
        await Broker.PublishAsync(Services.GetRequiredService<RabbitConnection>(), message);

    public async Task<T> QueryAsync<T>(Func<PaymentDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<PaymentDbContext>());
    }

    /// <summary>The names of the messages queued for one order, oldest first.</summary>
    public Task<List<string>> PublishedAsync(Guid orderId) => QueryAsync(async database =>
        (await database.Set<OutboxMessage>().AsNoTracking().OrderBy(row => row.Sequence).ToListAsync())
        .Where(row => JsonDocument.Parse(row.Payload).RootElement.GetProperty("orderId").GetGuid() == orderId)
        .Select(row => row.Type)
        .ToList());

    public Task<Payments.Payment?> FindAsync(Guid orderId) => QueryAsync(
        database => database.Payments.AsNoTracking().SingleOrDefaultAsync(row => row.OrderId == orderId));

    public Task WaitForStatusAsync(Guid orderId, PaymentStatus status) => ContainerStack.EventuallyAsync(
        async () => (await FindAsync(orderId))?.Status == status, $"the payment is {status}");

    public Task WaitForMessageAsync(Guid orderId, string type) => ContainerStack.EventuallyAsync(
        async () => (await PublishedAsync(orderId)).Contains(type), $"{type} is queued");

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private static async Task MigrateAsync(string connectionString)
    {
        var options = new DbContextOptionsBuilder<PaymentDbContext>().UseSqlServer(connectionString).Options;
        await using var database = new PaymentDbContext(options);
        await ContainerStack.CreateDatabaseAsync(
            () => database.Database.MigrateAsync(TestContext.Current.CancellationToken));
    }
}
