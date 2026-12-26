namespace Methi.Services.Ordering.Orders;

public record OrderSummary(Guid Id, string RestaurantName, decimal Total, DateTimeOffset PlacedAt, string Status);

public record OrderPage(IReadOnlyList<OrderSummary> Items, int Page, int PageSize, int TotalCount);

public record OrderItemDetails(string Name, decimal UnitPrice, int Quantity);

public record OrderDetails(
    Guid Id,
    string RestaurantName,
    decimal Total,
    DateTimeOffset PlacedAt,
    string Status,
    IReadOnlyList<OrderItemDetails> Items,
    Baskets.DeliveryDetails Delivery,
    string? CancellationReason,
    bool PaymentReleased);
