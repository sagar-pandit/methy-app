namespace Methi.Messaging.Contracts;

public sealed record OrderAwaitingRestaurant(Guid OrderId, Guid RestaurantId) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Events, "order.awaiting-restaurant");

    public IEnumerable<string> Problems() =>
        [.. Rules.Id(OrderId, nameof(OrderId)), .. Rules.Id(RestaurantId, nameof(RestaurantId))];
}

public sealed record OrderCancelled(Guid OrderId, Guid RestaurantId, string Reason) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Events, "order.cancelled");

    public IEnumerable<string> Problems() =>
    [
        .. Rules.Id(OrderId, nameof(OrderId)),
        .. Rules.Id(RestaurantId, nameof(RestaurantId)),
        .. Rules.Text(Reason, 50, nameof(Reason)),
    ];
}

/// <summary>The restaurant accepted and the money is taken.</summary>
public sealed record OrderConfirmed(Guid OrderId, Guid RestaurantId) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Events, "order.confirmed");

    public IEnumerable<string> Problems() =>
        [.. Rules.Id(OrderId, nameof(OrderId)), .. Rules.Id(RestaurantId, nameof(RestaurantId))];
}

/// <summary>The food is ready.</summary>
public sealed record OrderReady(Guid OrderId, Guid RestaurantId) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Events, "order.ready");

    public IEnumerable<string> Problems() =>
        [.. Rules.Id(OrderId, nameof(OrderId)), .. Rules.Id(RestaurantId, nameof(RestaurantId))];
}
