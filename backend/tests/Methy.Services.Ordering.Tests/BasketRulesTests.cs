using Methy.Services.Ordering.Baskets;

namespace Methy.Services.Ordering.Tests;

public class BasketRulesTests
{
    private static readonly Guid Dosa = Guid.NewGuid();
    private static readonly Guid Idli = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Setting_an_item_again_replaces_its_quantity()
    {
        var basket = new Basket { CustomerId = "asha" };

        basket.Set(Dosa, 2, Now);
        basket.Set(Dosa, 5, Now.AddMinutes(1));

        Assert.Equal(5, Assert.Single(basket.Lines).Quantity);
        Assert.Equal(Now, basket.Lines[0].AddedAt);
        Assert.Equal(Now.AddMinutes(1), basket.UpdatedAt);
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void The_limit_counts_every_other_item_once(int quantity, bool fits)
    {
        var basket = new Basket { CustomerId = "asha" };
        basket.Set(Dosa, 20, Now);
        basket.Set(Idli, 10, Now);
        basket.Set(Guid.NewGuid(), 20, Now);

        // 40 other items, plus at most 10 of this one.
        Assert.Equal(fits, basket.Fits(Idli, quantity - 10));
    }
}
