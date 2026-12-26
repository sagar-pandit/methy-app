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

        Assert.Equal(applies, order.PaymentHeld(Now, Later));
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

    [Theory]
    [InlineData(OrderStatus.PendingPayment, AnswerOutcome.Refused)]
    [InlineData(OrderStatus.AwaitingRestaurant, AnswerOutcome.Applied)]
    [InlineData(OrderStatus.Capturing, AnswerOutcome.Repeated)]
    [InlineData(OrderStatus.Preparing, AnswerOutcome.Repeated)]
    [InlineData(OrderStatus.Ready, AnswerOutcome.Repeated)]
    [InlineData(OrderStatus.Cancelled, AnswerOutcome.Refused)]
    public void Accept(OrderStatus from, AnswerOutcome outcome)
    {
        var order = OrderIn(from);

        Assert.Equal(outcome, order.Accept(Now, Later));
        Assert.Equal(outcome == AnswerOutcome.Applied ? OrderStatus.Capturing : from, order.Status);
    }

    [Theory]
    [InlineData(OrderStatus.PendingPayment, AnswerOutcome.Refused)]
    [InlineData(OrderStatus.AwaitingRestaurant, AnswerOutcome.Applied)]
    [InlineData(OrderStatus.Capturing, AnswerOutcome.Refused)]
    [InlineData(OrderStatus.Preparing, AnswerOutcome.Refused)]
    [InlineData(OrderStatus.Cancelled, AnswerOutcome.Refused)]
    public void Reject(OrderStatus from, AnswerOutcome outcome)
    {
        var order = OrderIn(from);

        Assert.Equal(outcome, order.Reject(Now));
        Assert.Equal(outcome == AnswerOutcome.Applied ? OrderStatus.Cancelled : from, order.Status);
    }

    [Fact]
    public void A_repeated_rejection_changes_nothing()
    {
        var order = OrderIn(OrderStatus.AwaitingRestaurant);
        order.Reject(Now);

        Assert.Equal(AnswerOutcome.Repeated, order.Reject(Later));
    }

    [Fact]
    public void An_answer_after_the_time_limit_is_refused()
    {
        var order = OrderIn(OrderStatus.AwaitingRestaurant);

        Assert.Equal(AnswerOutcome.Refused, order.Accept(Now.AddMinutes(8), Later));
        Assert.Equal(AnswerOutcome.Refused, order.Reject(Now.AddMinutes(8)));
    }

    [Theory]
    [InlineData(OrderStatus.AwaitingRestaurant, AnswerOutcome.Refused)]
    [InlineData(OrderStatus.Capturing, AnswerOutcome.Refused)]
    [InlineData(OrderStatus.Preparing, AnswerOutcome.Applied)]
    [InlineData(OrderStatus.Ready, AnswerOutcome.Repeated)]
    [InlineData(OrderStatus.Cancelled, AnswerOutcome.Refused)]
    public void Mark_ready(OrderStatus from, AnswerOutcome outcome)
    {
        var order = OrderIn(from);

        Assert.Equal(outcome, order.MarkReady(Now));
    }

    [Theory]
    [InlineData(OrderStatus.AwaitingRestaurant, false)]
    [InlineData(OrderStatus.Capturing, true)]
    [InlineData(OrderStatus.Preparing, false)]
    [InlineData(OrderStatus.Cancelled, false)]
    public void Capture_result(OrderStatus from, bool applies)
    {
        Assert.Equal(applies, OrderIn(from).Captured());
        var failed = OrderIn(from);
        Assert.Equal(applies, failed.CaptureFailed());
        if (applies)
        {
            Assert.Equal(CancellationReason.PaymentCaptureFailed, failed.CancellationReason);
        }
    }

    [Fact]
    public void An_overdue_capture_is_noticed_once_and_cancels_nothing()
    {
        var order = OrderIn(OrderStatus.Capturing);

        Assert.False(order.Expire(Later));
        Assert.False(order.CaptureOverdue(Now));
        Assert.True(order.CaptureOverdue(Later));
        Assert.False(order.CaptureOverdue(Later));
        Assert.Equal(OrderStatus.Capturing, order.Status);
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
        if (status == OrderStatus.Cancelled)
        {
            order.Decline();
        }
        else if (status != OrderStatus.PendingPayment)
        {
            order.PaymentHeld(Now, Now.AddMinutes(8));
        }

        if (status is OrderStatus.Capturing or OrderStatus.Preparing or OrderStatus.Ready)
        {
            order.Accept(Now, Now.AddMinutes(5));
        }

        if (status is OrderStatus.Preparing or OrderStatus.Ready)
        {
            order.Captured();
        }

        if (status == OrderStatus.Ready)
        {
            order.MarkReady(Now);
        }

        return order;
    }
}
