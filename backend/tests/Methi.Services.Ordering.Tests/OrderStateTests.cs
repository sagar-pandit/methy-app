using Methi.Services.Ordering.Orders;

namespace Methi.Services.Ordering.Tests;

/// <summary>Every cell of the event table in specs/004-place-and-pay-order/data-model.md.</summary>
public class OrderStateTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 13, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Now.AddHours(1);

    [Theory]
    [InlineData(OrderStatus.PendingPayment, true, OrderStatus.AwaitingRestaurant)]
    [InlineData(OrderStatus.AwaitingRestaurant, false, OrderStatus.AwaitingRestaurant)]
    [InlineData(OrderStatus.Cancelled, false, OrderStatus.Cancelled)]
    public void Payment_authorised(OrderStatus from, bool applies, OrderStatus to)
    {
        var order = OrderIn(from);

        Assert.Equal(applies, order.PaymentHeld(Later));
        Assert.Equal(to, order.Status);
        if (applies)
        {
            Assert.Equal(Later, order.DeadlineAt);
        }
    }

    [Theory]
    [InlineData(OrderStatus.PendingPayment, true, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.AwaitingRestaurant, false, OrderStatus.AwaitingRestaurant)]
    [InlineData(OrderStatus.Cancelled, false, OrderStatus.Cancelled)]
    public void Payment_declined(OrderStatus from, bool applies, OrderStatus to)
    {
        var order = OrderIn(from);

        Assert.Equal(applies, order.Decline());
        Assert.Equal(to, order.Status);
        if (applies)
        {
            Assert.Equal(CancellationReason.PaymentDeclined, order.CancellationReason);
            Assert.Null(order.DeadlineAt);
        }
    }

    [Theory]
    [InlineData(OrderStatus.PendingPayment, false)]
    [InlineData(OrderStatus.AwaitingRestaurant, false)]
    [InlineData(OrderStatus.Cancelled, true)]
    public void Payment_voided_records_the_release_of_a_cancelled_order_only(OrderStatus from, bool recorded)
    {
        var order = OrderIn(from);

        order.Released(Now);
        order.Released(Later);

        Assert.Equal(from, order.Status);
        Assert.Equal(recorded ? Now : null, order.PaymentReleasedAt);
    }

    [Theory]
    [InlineData(OrderStatus.PendingPayment, true, CancellationReason.PaymentTimedOut)]
    [InlineData(OrderStatus.AwaitingRestaurant, true, CancellationReason.RestaurantDidNotRespond)]
    [InlineData(OrderStatus.Cancelled, false, CancellationReason.PaymentDeclined)]
    public void Time_limit_passed(OrderStatus from, bool applies, CancellationReason reason)
    {
        var order = OrderIn(from);

        Assert.Equal(applies, order.Expire(Later));
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(reason, order.CancellationReason);
    }

    [Theory]
    [InlineData(OrderStatus.PendingPayment)]
    [InlineData(OrderStatus.AwaitingRestaurant)]
    public void Nothing_happens_before_the_time_limit(OrderStatus from)
    {
        var order = OrderIn(from);

        Assert.False(order.Expire(Now.AddMinutes(4)));
        Assert.Equal(from, order.Status);
    }

    // Reaches each state as a real order does. The limit is five minutes away.
    private static Order OrderIn(OrderStatus status)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            CustomerId = "asha",
            RestaurantName = "Spice Route",
            AddressLine = "1 MG Road",
            City = "Pune",
            Pincode = "411001",
            Phone = "9876543210",
            RequestHash = "",
            DeadlineAt = Now.AddMinutes(5),
        };
        if (status == OrderStatus.AwaitingRestaurant)
        {
            order.PaymentHeld(Now.AddMinutes(8));
        }
        else if (status == OrderStatus.Cancelled)
        {
            order.Decline();
        }

        return order;
    }
}
