using Methi.Services.Ordering.Orders;

namespace Methi.Services.Ordering.StaffOrders;

/// <summary>What the restaurant needs to prepare an order. No address, phone or payment details.</summary>
public record StaffOrder(
    Guid Id,
    string Status,
    decimal Total,
    DateTimeOffset PlacedAt,
    DateTimeOffset? RespondBy,
    string? CancellationReason,
    IReadOnlyList<OrderItemDetails> Items)
{
    public static StaffOrder From(Order order) => new(
        order.Id,
        order.Status.ToString(),
        order.Total,
        order.PlacedAt,
        order.Status == OrderStatus.AwaitingRestaurant ? order.DeadlineAt : null,
        order.CancellationReason?.ToString(),
        [.. order.Lines
            .OrderBy(line => line.Name)
            .Select(line => new OrderItemDetails(line.Name, line.UnitPrice, line.Quantity))]);
}

public record StaffOrderPage(IReadOnlyList<StaffOrder> Items, int Page, int PageSize, int TotalCount);
