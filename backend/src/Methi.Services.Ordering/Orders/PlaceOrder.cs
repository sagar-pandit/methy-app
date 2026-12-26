using System.Security.Claims;
using Methi.Services.Ordering.Customers;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Methi.Services.Ordering.Orders;

public record AcceptedOrder(Guid Id, string Status);

/// <summary><c>POST /api/v1/orders</c>: accepted before the payment is made.</summary>
public static class PlaceOrder
{
    private const string KeyHeader = "Idempotency-Key";

    public static async Task<Results<Accepted<AcceptedOrder>, ValidationProblem, ProblemHttpResult>> HandleAsync(
        CheckoutRequest request,
        [FromHeader(Name = KeyHeader)] Guid? idempotencyKey,
        ClaimsPrincipal user,
        Checkout checkout,
        CancellationToken cancellationToken)
    {
        if (idempotencyKey is not { } key || key == Guid.Empty)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [KeyHeader] = [$"The {KeyHeader} header is required."],
            });
        }

        var result = await checkout.PlaceAsync(user.Id(), key, request, cancellationToken);
        return result.Order is { } order
            ? TypedResults.Accepted($"/api/v1/orders/{order.Id}", new AcceptedOrder(order.Id, order.Status.ToString()))
            : Refuse(result);
    }

    private static ProblemHttpResult Refuse(CheckoutResult result) => Refusal.Because(
        result.Code,
        Title(result.Code),
        result.Code == "key-reused" ? StatusCodes.Status422UnprocessableEntity : StatusCodes.Status409Conflict,
        result.Items,
        result.City);

    private static string Title(string code) => code switch
    {
        "basket-empty" => "Your basket is empty.",
        "basket-changed" => "Your basket has changed.",
        "menu-not-ready" => "The menu is not ready yet. Please try again shortly.",
        "restaurant-unavailable" => "This restaurant is no longer taking orders.",
        "restaurant-closed" => "This restaurant is closed now.",
        "item-unavailable" => "An item in your basket is not available.",
        "price-changed" => "Prices have changed.",
        "delivery-city-mismatch" => "This restaurant does not deliver to that city.",
        _ => "This key has already placed a different order.",
    };
}
