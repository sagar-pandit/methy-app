namespace Methy.Services.Ordering.Baskets;

/// <summary>What one customer is about to order, from one restaurant.</summary>
public class Basket
{
    public const int MaxOfOneItem = 20;
    public const int MaxItems = 50;

    /// <summary>The <c>sub</c> of the customer's token.</summary>
    public required string CustomerId { get; init; }

    public Guid RestaurantId { get; set; }

    /// <summary>Changes with every change to the basket, so that two changes at once cannot mix.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    public byte[] RowVersion { get; } = [];
    public List<BasketLine> Lines { get; } = [];

    public void Set(Guid itemId, int quantity, DateTimeOffset now)
    {
        var line = Lines.SingleOrDefault(candidate => candidate.ItemId == itemId);
        if (line is null)
        {
            Lines.Add(new BasketLine { CustomerId = CustomerId, ItemId = itemId, Quantity = quantity, AddedAt = now });
        }
        else
        {
            line.Quantity = quantity;
        }

        UpdatedAt = now;
    }

    /// <summary>Whether setting this item to this quantity keeps the basket within its limit.</summary>
    public bool Fits(Guid itemId, int quantity) =>
        Lines.Where(line => line.ItemId != itemId).Sum(line => line.Quantity) + quantity <= MaxItems;
}

public class BasketLine
{
    public required string CustomerId { get; init; }
    public Guid ItemId { get; init; }
    public int Quantity { get; set; }

    /// <summary>Lines are shown in the order they were added.</summary>
    public DateTimeOffset AddedAt { get; init; }
}
