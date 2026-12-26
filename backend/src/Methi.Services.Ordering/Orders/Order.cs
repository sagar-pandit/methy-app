namespace Methi.Services.Ordering.Orders;

public enum OrderStatus
{
    PendingPayment,
    AwaitingRestaurant,

    /// <summary>The restaurant accepted, and the money is being taken.</summary>
    Capturing,
    Preparing,
    Ready,
    Cancelled,
}

public enum CancellationReason
{
    PaymentDeclined,
    PaymentTimedOut,
    RestaurantDidNotRespond,
    RestaurantRejected,
    PaymentCaptureFailed,
}

/// <summary>What became of an answer from the restaurant.</summary>
public enum AnswerOutcome
{
    Applied,

    /// <summary>The order already had this answer, so nothing changed.</summary>
    Repeated,
    Refused,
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

    /// <summary>When the money was held. Empty for an order the restaurant never saw.</summary>
    public DateTimeOffset? ReachedRestaurantAt { get; private set; }

    public DateTimeOffset? AcceptedAt { get; private set; }
    public DateTimeOffset? ReadyAt { get; private set; }

    /// <summary>Unique for the customer, so that one checkout makes at most one order (research.md, R7).</summary>
    public Guid IdempotencyKey { get; init; }

    public required string RequestHash { get; init; }
    public byte[] RowVersion { get; } = [];
    public List<OrderLine> Lines { get; } = [];

    /// <summary>The money is held. Returns false if the order is no longer waiting for that.</summary>
    public bool PaymentHeld(DateTimeOffset now, DateTimeOffset restaurantDeadline)
    {
        if (Status != OrderStatus.PendingPayment)
        {
            return false;
        }

        Status = OrderStatus.AwaitingRestaurant;
        ReachedRestaurantAt = now;
        DeadlineAt = restaurantDeadline;
        return true;
    }

    /// <summary>A declined payment. Returns false if the order is no longer waiting for one.</summary>
    public bool Decline() => Status == OrderStatus.PendingPayment && Cancel(Orders.CancellationReason.PaymentDeclined);

    /// <summary>The restaurant takes the order. It is too late once the time limit has passed.</summary>
    public AnswerOutcome Accept(DateTimeOffset now, DateTimeOffset captureDeadline)
    {
        if (AcceptedAt is not null)
        {
            return AnswerOutcome.Repeated;
        }

        if (!IsWaitingForRestaurant(now))
        {
            return AnswerOutcome.Refused;
        }

        Status = OrderStatus.Capturing;
        AcceptedAt = now;
        DeadlineAt = captureDeadline;
        return AnswerOutcome.Applied;
    }

    public AnswerOutcome Reject(DateTimeOffset now)
    {
        if (CancellationReason == Orders.CancellationReason.RestaurantRejected)
        {
            return AnswerOutcome.Repeated;
        }

        return IsWaitingForRestaurant(now) && Cancel(Orders.CancellationReason.RestaurantRejected)
            ? AnswerOutcome.Applied
            : AnswerOutcome.Refused;
    }

    public AnswerOutcome MarkReady(DateTimeOffset now)
    {
        if (ReadyAt is not null)
        {
            return AnswerOutcome.Repeated;
        }

        if (Status != OrderStatus.Preparing)
        {
            return AnswerOutcome.Refused;
        }

        Status = OrderStatus.Ready;
        ReadyAt = now;
        return AnswerOutcome.Applied;
    }

    /// <summary>The money is taken. Returns false if the order is not waiting for that.</summary>
    public bool Captured()
    {
        if (Status != OrderStatus.Capturing)
        {
            return false;
        }

        Status = OrderStatus.Preparing;
        DeadlineAt = null;
        return true;
    }

    public bool CaptureFailed() =>
        Status == OrderStatus.Capturing && Cancel(Orders.CancellationReason.PaymentCaptureFailed);

    /// <summary>The time limit of a state that ends in cancellation has passed.</summary>
    public bool Expire(DateTimeOffset now)
    {
        if (DeadlineAt is null || DeadlineAt > now)
        {
            return false;
        }

        return Status switch
        {
            OrderStatus.PendingPayment => Cancel(Orders.CancellationReason.PaymentTimedOut),
            OrderStatus.AwaitingRestaurant => Cancel(Orders.CancellationReason.RestaurantDidNotRespond),
            _ => false,
        };
    }

    /// <summary>
    /// Taking the money is overdue. The order is not cancelled, because the money may have been taken.
    /// Returns true once, so that the alert is raised once.
    /// </summary>
    public bool CaptureOverdue(DateTimeOffset now)
    {
        if (Status != OrderStatus.Capturing || DeadlineAt is null || DeadlineAt > now)
        {
            return false;
        }

        DeadlineAt = null;
        return true;
    }

    private bool IsWaitingForRestaurant(DateTimeOffset now) =>
        Status == OrderStatus.AwaitingRestaurant && DeadlineAt > now;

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
