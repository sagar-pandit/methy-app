using Methy.Services.Ordering.Customers;

namespace Methy.Services.Ordering.Orders;

/// <summary><c>/api/v1/orders</c>: placing orders and following them.</summary>
public static class OrderSetup
{
    public static void AddOrders(this IHostApplicationBuilder builder)
    {
        builder.Services.Configure<OrderingOptions>(builder.Configuration.GetSection(OrderingOptions.Section));
        builder.Services.AddScoped<Checkout>();
    }

    public static void MapOrders(this IEndpointRouteBuilder app)
    {
        var orders = app.MapGroup("/api/v1/orders").RequireAuthorization(Customer.Policy);
        orders.MapPost("", PlaceOrder.HandleAsync);
        orders.MapGet("", OrderQueries.ListAsync);
        orders.MapGet("/{orderId:guid}", OrderQueries.GetAsync);
    }
}
