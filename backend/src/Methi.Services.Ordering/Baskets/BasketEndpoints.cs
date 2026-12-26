using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Methi.Services.Ordering.Customers;
using Methi.Services.Ordering.Data;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Methi.Services.Ordering.Baskets;

public record SetBasketItemRequest(
    [property: Range(1, Basket.MaxOfOneItem)] int Quantity,
    bool ReplaceBasket = false);

/// <summary><c>/api/v1/basket</c>: the caller's own basket.</summary>
public static class BasketEndpoints
{
    public static void MapBasket(this IEndpointRouteBuilder app)
    {
        var basket = app.MapGroup("/api/v1/basket").RequireAuthorization(Customer.Policy);
        basket.MapGet("", GetAsync);
        basket.MapPut("/items/{itemId:guid}", SetItemAsync);
        basket.MapDelete("/items/{itemId:guid}", RemoveItemAsync);
    }

    private static async Task<Ok<BasketView>> GetAsync(
        ClaimsPrincipal user, OrderingDbContext database, TimeProvider clock, CancellationToken cancellationToken) =>
        TypedResults.Ok(await database.ViewBasketAsync(user.Id(), clock.GetUtcNow(), cancellationToken));

    private static async Task<Results<Ok<BasketView>, NotFound, ProblemHttpResult>> SetItemAsync(
        Guid itemId,
        SetBasketItemRequest request,
        ClaimsPrincipal user,
        BasketChanges changes,
        OrderingDbContext database,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var change = await changes.SetItemAsync(user.Id(), itemId, request, cancellationToken);
        return change switch
        {
            BasketChange.Done =>
                TypedResults.Ok(await database.ViewBasketAsync(user.Id(), clock.GetUtcNow(), cancellationToken)),
            BasketChange.UnknownItem => TypedResults.NotFound(),
            _ => Refuse(change),
        };
    }

    private static async Task<Ok<BasketView>> RemoveItemAsync(
        Guid itemId,
        ClaimsPrincipal user,
        BasketChanges changes,
        OrderingDbContext database,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        await changes.RemoveItemAsync(user.Id(), itemId, cancellationToken);
        return TypedResults.Ok(await database.ViewBasketAsync(user.Id(), clock.GetUtcNow(), cancellationToken));
    }

    private static ProblemHttpResult Refuse(BasketChange change) => change switch
    {
        BasketChange.OtherRestaurant =>
            Refusal.Because("other-restaurant", "Your basket holds items from another restaurant."),
        BasketChange.ItemUnavailable => Refusal.Because("item-unavailable", "This item is not available."),
        BasketChange.BasketFull =>
            Refusal.Because("basket-full", $"A basket holds at most {Basket.MaxItems} items."),
        _ => Refusal.Because("basket-changed", "Your basket changed at the same time. Please try again."),
    };
}
