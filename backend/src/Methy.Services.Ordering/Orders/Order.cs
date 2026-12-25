namespace Methy.Services.Ordering.Orders;

public enum OrderStatus
{
    PendingPayment,
    AwaitingRestaurant,
    Cancelled,
}

public enum CancellationReason
{
    PaymentDeclined,
    PaymentTimedOut,
    RestaurantDidNotRespond,
}

/// <summary>A placed basket. Only Ordering changes what state it is in (ADR-004).</summary>
public class Order
{
    public Guid Id { get; init; }
    public required string CustomerId { get; init; }
    public Guid RestaurantId { get; init; }
    public required string RestaurantName { get; init; }
    public OrderStatus Status { get; private set; }
    public CancellationReason? CancellationReason { get; private set; }
    public decimal Total { get; init; }
    public required string AddressLine { get; init; }
    public required string City { get; init; }
    public required string Pincode { get; init; }
    public required string Phone { get; init; }
    public DateTimeOffset PlacedAt { get; init; }

    /// <summary>When waiting ends. Empty once nothing is being waited for.</summary>
    public DateTimeOffset? DeadlineAt { get; set; }

    public DateTimeOffset? PaymentReleasedAt { get; private set; }

    /// <summary>Unique for the customer, so that one checkout makes at most one order (research.md, R7).</summary>
    public Guid IdempotencyKey { get; init; }

    public required string RequestHash { get; init; }
    public byte[] RowVersion { get; } = [];
    public List<OrderLine> Lines { get; } = [];

    /// <summary>The money is held. Returns false if the order is no longer waiting for that.</summary>
    public bool PaymentHeld(DateTimeOffset restaurantDeadline)
    {
        if (Status != OrderStatus.PendingPayment)
        {
            return false;
        }

        Status = OrderStatus.AwaitingRestaurant;
        DeadlineAt = restaurantDeadline;
        return true;
    }

    /// <summary>A declined payment. Returns false if the order is no longer waiting for one.</summary>
    public bool Decline() => Status == OrderStatus.PendingPayment && Cancel(Orders.CancellationReason.PaymentDeclined);

    /// <summary>The time limit of the current state has passed. Returns false if there is none to pass.</summary>
    public bool Expire(DateTimeOffset now)
    {
        if (DeadlineAt is null || DeadlineAt > now)
        {
            return false;
        }

        return Cancel(Status == OrderStatus.PendingPayment
            ? Orders.CancellationReason.PaymentTimedOut
            : Orders.CancellationReason.RestaurantDidNotRespond);
    }

    /// <summary>Payment has released the money of a cancelled order.</summary>
    public void Released(DateTimeOffset now)
    {
        if (Status == OrderStatus.Cancelled)
        {
            PaymentReleasedAt ??= now;
        }
    }

    // A cancelled order never changes again.
    private bool Cancel(CancellationReason reason)
    {
        if (Status == OrderStatus.Cancelled)
        {
            return false;
        }

        Status = OrderStatus.Cancelled;
        CancellationReason = reason;
        DeadlineAt = null;
        return true;
    }
}

/// <summary>An item as it was when the order was placed.</summary>
public class OrderLine
{
    public Guid OrderId { get; init; }
    public Guid ItemId { get; init; }
    public required string Name { get; init; }
    public decimal UnitPrice { get; init; }
    public int Quantity { get; init; }
}
