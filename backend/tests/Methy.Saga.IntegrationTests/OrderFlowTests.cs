extern alias PaymentApp;

using Methy.Tests;
using Microsoft.EntityFrameworkCore;
using PaymentStatus = PaymentApp::Methy.Services.Payment.Payments.PaymentStatus;

namespace Methy.Saga.IntegrationTests;

public class OrderFlowTests(ContainerStack stack)
{
    [Fact]
    public async Task A_paid_order_waits_for_the_restaurant()
    {
        await using var shop = await Shop.OpenAsync(stack);

        var order = await shop.PlaceOrderAsync();

        await shop.WaitForOrderAsync(order, "AwaitingRestaurant");
        var payment = await shop.PaymentAsync(database =>
            database.Payments.SingleAsync(row => row.OrderId == order));
        Assert.Equal((PaymentStatus.Authorised, 120m), (payment.Status, payment.Amount));
    }
}
