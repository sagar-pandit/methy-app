using Prometheus;

namespace Methi.Services.Ordering.Orders;

public static class OrderMetrics
{
    private static readonly Counter Orders = Metrics.CreateCounter(
        "methi_orders_total", "Orders that have entered each status.", "status");

    public static void Count(OrderStatus status) => Orders.WithLabels(status.ToString()).Inc();
}
