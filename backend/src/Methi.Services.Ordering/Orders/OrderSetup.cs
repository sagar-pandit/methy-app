using Methi.Services.Ordering.Customers;

namespace Methi.Services.Ordering.Orders;

/// <summary><c>/api/v1/orders</c>: placing orders and following them.</summary>
public static class OrderSetup
{
    public static void AddOrders(this IHostApplicationBuilder builder)
    {
        builder.Services.Configure<OrderingOptions>(builder.Configuration.GetSection(OrderingOptions.Section));
        builder.Services.AddScoped<Checkout>();
        builder.Services.AddSingleton<Deadlines>();
        builder.Services.AddHostedService<DeadlineWorker>();
    }

    public static void MapOrders(this IEndpointRouteBuilder app)
    {
        var orders = app.MapGroup("/api/v1/orders").RequireAuthorization(Customer.Policy);
        orders.MapPost("", PlaceOrder.HandleAsync);
        orders.MapGet("", OrderQueries.ListAsync);
        orders.MapGet("/{orderId:guid}", OrderQueries.GetAsync);
    }
}
