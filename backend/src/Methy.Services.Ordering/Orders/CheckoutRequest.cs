using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Methy.Messaging.Contracts;

namespace Methy.Services.Ordering.Orders;

/// <summary>What the customer saw when they pressed "Place order".</summary>
public record CheckoutRequest(
    Guid RestaurantId,
    [property: Required, MinLength(1), MaxLength(Baskets.Basket.MaxItems)] IReadOnlyList<CheckoutItem> Items,
    [property: Required] DeliveryRequest Delivery,
    [property: Required, StringLength(AuthorisePayment.TokenMaxLength),
        RegularExpression(AuthorisePayment.TokenPattern)] string PaymentToken)
{
    /// <summary>The same for two requests that ask for the same thing (research.md, R7).</summary>
    public string Hash()
    {
        var items = Items.OrderBy(item => item.ItemId).Select(item =>
            string.Create(CultureInfo.InvariantCulture, $"{item.ItemId}:{item.Quantity}:{item.Price:F2}"));
        var text = string.Join(
            '\n',
            [
                RestaurantId.ToString(), string.Join(',', items), Delivery.AddressLine, Delivery.City,
                Delivery.Pincode, Delivery.Phone, PaymentToken,
            ]);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    // Never prints the payment reference, in case a whole request is ever logged.
    public override string ToString() => $"Checkout of {Items.Count} items";
}

public record CheckoutItem(
    Guid ItemId,
    [property: Range(1, Baskets.Basket.MaxOfOneItem)] int Quantity,
    decimal Price);

public record DeliveryRequest(
    [property: Required, StringLength(200)] string AddressLine,
    [property: Required, StringLength(100)] string City,
    [property: Required, RegularExpression("^[1-9][0-9]{5}$")] string Pincode,
    [property: Required, RegularExpression("^[6-9][0-9]{9}$")] string Phone);
