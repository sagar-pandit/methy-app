namespace Methi.Services.Ordering.Orders;

public record PriceChange(Guid ItemId, string Name, decimal OldPrice, decimal NewPrice);

public record ItemReference(Guid ItemId, string Name);

/// <summary>An accepted order, or why nothing was ordered.</summary>
public record CheckoutResult
{
    public Order? Order { get; init; }
    public string Code { get; init; } = "";
    public object? Items { get; init; }

    /// <summary>The city the restaurant delivers in, when that is why.</summary>
    public string? City { get; init; }

    public static CheckoutResult Accepted(Order order) => new() { Order = order };

    public static CheckoutResult Refused(string code, object? items = null) => new() { Code = code, Items = items };
}
