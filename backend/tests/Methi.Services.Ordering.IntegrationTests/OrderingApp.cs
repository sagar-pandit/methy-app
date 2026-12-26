using System.Net.Http.Headers;
using Methi.Messaging.Contracts;
using Methi.Messaging.Rabbit;
using Methi.Services.Ordering.Data;
using Methi.Tests;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace Methi.Services.Ordering.IntegrationTests;

/// <summary>
/// Ordering with a database and a virtual host of its own, and a clock that the test moves. Messages
/// that another service would send are handed to the handlers directly.
/// </summary>
public sealed class OrderingApp : IAsyncDisposable
{
    /// <summary>Wednesday 13:00 in India.</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 23, 13, 0, 0, TimeSpan.FromHours(5.5));

    private readonly WebApplicationFactory<Program> _factory;

    private OrderingApp(WebApplicationFactory<Program> factory) => _factory = factory;

    public FakeTimeProvider Clock { get; } = new(Now);
    public IServiceProvider Services => _factory.Services;

    public static async Task<OrderingApp> StartAsync(
        ContainerStack stack, Action<IServiceCollection>? configure = null)
    {
        var settings = await stack.NewBrokerAsync();
        settings["ConnectionStrings:Default"] = stack.NewDatabase();
        settings["Jwt:Issuer"] = TestTokens.Issuer;
        OrderingApp? app = null;
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, TestTokens.Trust);
                services.Replace(ServiceDescriptor.Singleton<TimeProvider>(_ => app!.Clock));
                configure?.Invoke(services);
            });
        });
        app = new OrderingApp(factory);
        await MigrateAsync(settings["ConnectionStrings:Default"]!);
        return app;
    }

    public HttpClient CreateClient(string? token = null)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token ?? TestTokens.Create(roles: ["customer"]));
        return client;
    }

    /// <summary>Publishes as another service would.</summary>
    public async Task PublishAsync<TMessage>(TMessage message)
        where TMessage : IMessage =>
        await Broker.PublishAsync(Services.GetRequiredService<RabbitConnection>(), message);

    public async Task<T> QueryAsync<T>(Func<OrderingDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<OrderingDbContext>());
    }

    public async Task SaveAsync(Action<OrderingDbContext> change)
    {
        await using var scope = Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<OrderingDbContext>();
        change(database);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // Before the service starts, as the migrate step does in the local stack.
    private static async Task MigrateAsync(string connectionString)
    {
        var options = new DbContextOptionsBuilder<OrderingDbContext>().UseSqlServer(connectionString).Options;
        await using var database = new OrderingDbContext(options);
        await ContainerStack.CreateDatabaseAsync(
            () => database.Database.MigrateAsync(TestContext.Current.CancellationToken));
    }
}
