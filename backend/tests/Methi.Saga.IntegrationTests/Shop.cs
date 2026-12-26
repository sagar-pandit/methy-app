extern alias CatalogApp;
extern alias OrderingApp;
extern alias PaymentApp;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Methi.Messaging.Contracts;
using Methi.Messaging.Rabbit;
using Methi.Tests;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using RabbitMQ.Client;
using CatalogDbContext = CatalogApp::Methi.Services.Catalog.Data.CatalogDbContext;
using OrderingDbContext = OrderingApp::Methi.Services.Ordering.Data.OrderingDbContext;
using PaymentDbContext = PaymentApp::Methi.Services.Payment.Data.PaymentDbContext;

namespace Methi.Saga.IntegrationTests;

/// <summary>
/// Ordering and Payment as they run in the local stack: each with its own database, talking only
/// through the broker. Either can be started late, stopped or started twice. Catalog joins them when a test
/// needs more than its news.
/// </summary>
public sealed class Shop : IAsyncDisposable
{
    /// <summary>Wednesday 13:00 in India.</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 23, 13, 0, 0, TimeSpan.FromHours(5.5));

    public static readonly Guid Restaurant = new("10000000-0000-0000-0000-000000000001");
    public static readonly Guid Dosa = new("20000000-0000-0000-0000-000000000001");
    public const string Staff = "vikram";

    private readonly Dictionary<string, string?> _broker;
    private readonly string _orderingDatabase;
    private readonly string _paymentDatabase;
    private readonly List<IAsyncDisposable> _running = [];
    private readonly List<IServiceProvider> _ordering = [];
    private readonly List<IServiceProvider> _payment = [];
    private HttpClient? _customer;

    private Shop(Dictionary<string, string?> broker, string orderingDatabase, string paymentDatabase) =>
        (_broker, _orderingDatabase, _paymentDatabase) = (broker, orderingDatabase, paymentDatabase);

    public FakeTimeProvider Clock { get; } = new(Now);
    private HttpClient Customer => _customer ?? throw new InvalidOperationException("Start Ordering first.");

    /// <summary>A shop with both databases migrated and no service running yet.</summary>
    public static async Task<Shop> CreateAsync(ContainerStack stack, Dictionary<string, string?>? broker = null)
    {
        var shop = new Shop(broker ?? await stack.NewBrokerAsync(), stack.NewDatabase(), stack.NewDatabase());
        await MigrateAsync(new OrderingDbContext(Options<OrderingDbContext>(shop._orderingDatabase)));
        await MigrateAsync(new PaymentDbContext(Options<PaymentDbContext>(shop._paymentDatabase)));
        return shop;
    }

    public static async Task<Shop> OpenAsync(ContainerStack stack)
    {
        var shop = await CreateAsync(stack);
        shop.StartOrdering();
        shop.StartPayment();
        await shop.AnnounceMenuAsync();
        return shop;
    }

    public void StartOrdering()
    {
        var factory = new WebApplicationFactory<OrderingApp::Program>().WithWebHostBuilder(builder =>
        {
            Configure(builder, _orderingDatabase);
            builder.UseSetting("Jwt:Issuer", TestTokens.Issuer);
            builder.UseSetting("Ordering:Poll", "00:00:00.100");
            builder.ConfigureTestServices(services => services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme, TestTokens.Trust));
        });
        _ordering.Add(factory.Services);
        _running.Add(factory);
        _customer = factory.CreateClient();
        _customer.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(roles: ["customer"]));
    }

    /// <summary>Starts Catalog with an empty database, and returns an administrator's client.</summary>
    public async Task<HttpClient> StartCatalogAsync(ContainerStack stack)
    {
        var database = stack.NewDatabase();
        await MigrateAsync(new CatalogDbContext(Options<CatalogDbContext>(database)));
        var factory = new WebApplicationFactory<CatalogApp::Program>().WithWebHostBuilder(builder =>
        {
            Configure(builder, database);
            builder.UseSetting("Jwt:Issuer", TestTokens.Issuer);
            builder.ConfigureTestServices(services => services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme, TestTokens.Trust));
        });
        _running.Add(factory);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(roles: ["admin"]));
        return client;
    }

    public void StartPayment()
    {
        var factory = new WebApplicationFactory<PaymentApp::Program>().WithWebHostBuilder(builder =>
        {
            Configure(builder, _paymentDatabase);
            builder.UseSetting("Payment:Poll", "00:00:00.100");
            builder.UseSetting("Payment:ProviderTimeout", "00:00:00.500");
            builder.ConfigureTestServices(_ => { });
        });
        _payment.Add(factory.Services);
        _running.Add(factory);
    }

    /// <summary>Catalog's news that a person works at the restaurant.</summary>
    public async Task AnnounceStaffAsync()
    {
        await PublishAsync(new StaffChanged(Staff, Restaurant, 1, IsActive: true));
        await ContainerStack.EventuallyAsync(
            () => OrderingAsync(database => database.Staff.AnyAsync()), "the staff link is copied");
    }

    /// <summary>What the restaurant says about an order: accept, reject or ready.</summary>
    public async Task<HttpStatusCode> AnswerAsync(Guid order, string answer)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/staff/orders/{order}/{answer}");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", TestTokens.Create(subject: Staff, roles: ["restaurant-staff"]));
        using var response = await Customer.SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    /// <summary>Stops every copy of Ordering, as a restart does.</summary>
    public async Task StopOrderingAsync()
    {
        foreach (var factory in _running.OfType<WebApplicationFactory<OrderingApp::Program>>().ToList())
        {
            await factory.DisposeAsync();
            _running.Remove(factory);
        }

        _ordering.Clear();
    }

    public async Task StopPaymentAsync()
    {
        foreach (var factory in _running.OfType<WebApplicationFactory<PaymentApp::Program>>().ToList())
        {
            await factory.DisposeAsync();
            _running.Remove(factory);
        }

        _payment.Clear();
    }

    /// <summary>Catalog's news of one open restaurant that sells dosa.</summary>
    public async Task AnnounceMenuAsync()
    {
        await PublishAsync(new RestaurantChanged(
            Restaurant, 1, "Spice Route", "1 MG Road", "Pune", "411001", IsActive: true,
            [new OpeningPeriodData(DayOfWeek.Wednesday, new TimeOnly(9, 0), new TimeOnly(22, 0))]));
        await PublishAsync(new MenuChanged(
            Restaurant, [new MenuItemData(Dosa, 1, "Dosa", 120m, IsAvailable: true, IsActive: true)]));
        await ContainerStack.EventuallyAsync(
            () => OrderingAsync(async database =>
                await database.MenuItems.AnyAsync() && await database.Restaurants.AnyAsync()),
            "the menu is copied");
    }

    public async Task PublishAsync<TMessage>(TMessage message, Guid? messageId = null)
        where TMessage : IMessage
    {
        var services = _ordering.Concat(_payment).First();
        await Broker.PublishAsync(services.GetRequiredService<RabbitConnection>(), message, messageId);
    }

    public async Task<IChannel> ChannelAsync() =>
        await _ordering[0].GetRequiredService<RabbitConnection>()
            .CreateChannelAsync(TestContext.Current.CancellationToken);

    /// <summary>Fills the basket with one dosa and checks out.</summary>
    public async Task<Guid> PlaceOrderAsync(string token = "tok_approve")
    {
        using var response = await CheckOutAsync(Restaurant, Dosa, 120m, token);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Accepted>(TestContext.Current.CancellationToken))!.Id;
    }

    /// <summary>Fills the basket with one dish and tries to order it.</summary>
    public async Task<HttpResponseMessage> CheckOutAsync(
        Guid restaurant, Guid dish, decimal price, string token = "tok_approve")
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var put = await Customer.PutAsJsonAsync(
            $"/api/v1/basket/items/{dish}", new { quantity = 1 }, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders")
        {
            Content = JsonContent.Create(new
            {
                restaurantId = restaurant,
                items = new[] { new { itemId = dish, quantity = 1, price } },
                delivery = new
                {
                    addressLine = "12 FC Road",
                    city = "Pune",
                    pincode = "411004",
                    phone = "9876543210",
                },
                paymentToken = token,
            }),
        };
        message.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await Customer.SendAsync(message, cancellationToken);
    }

    public async Task<OrderState> GetOrderAsync(Guid id) =>
        (await Customer.GetFromJsonAsync<OrderState>(
            $"/api/v1/orders/{id}", TestContext.Current.CancellationToken))!;

    public Task WaitForOrderAsync(Guid id, string status) => ContainerStack.EventuallyAsync(
        async () => (await GetOrderAsync(id)).Status == status, $"the order is {status}", seconds: 60);

    public async Task<T> OrderingAsync<T>(Func<OrderingDbContext, Task<T>> query)
    {
        await using var scope = _ordering[0].CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<OrderingDbContext>());
    }

    public async Task<T> PaymentAsync<T>(Func<PaymentDbContext, Task<T>> query)
    {
        await using var scope = _payment[0].CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<PaymentDbContext>());
    }

    public async ValueTask DisposeAsync()
    {
        _customer?.Dispose();
        foreach (var factory in _running)
        {
            await factory.DisposeAsync();
        }
    }

    private void Configure(IWebHostBuilder builder, string database)
    {
        foreach (var (key, value) in _broker)
        {
            builder.UseSetting(key, value);
        }

        builder.UseSetting("ConnectionStrings:Default", database);
        builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock)));
    }

    private static DbContextOptions<TContext> Options<TContext>(string database)
        where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>().UseSqlServer(database).Options;

    private static async Task MigrateAsync(DbContext database)
    {
        await using (database)
        {
            await ContainerStack.CreateDatabaseAsync(
                () => database.Database.MigrateAsync(TestContext.Current.CancellationToken));
        }
    }

    public sealed record Accepted(Guid Id);

    public sealed record OrderState(string Status, string? CancellationReason, bool PaymentReleased);
}
