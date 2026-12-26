using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Methi.Services.Ordering.Data;
using Methi.Services.Ordering.Orders;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.StaffOrders;

/// <summary>The orders that have reached the caller's restaurant. Others are as if they did not exist.</summary>
public static class StaffOrderQueries
{
    public static async Task<Results<Ok<StaffOrderPage>, ValidationProblem, ProblemHttpResult>> ListAsync(
        ClaimsPrincipal user,
        OrderingDbContext database,
        CancellationToken cancellationToken,
        string status = nameof(OrderStatus.AwaitingRestaurant),
        [Range(1, 10_000)] int page = 1,
        [Range(1, 50)] int pageSize = 20)
    {
        if (status == nameof(OrderStatus.PendingPayment) || !Enum.GetNames<OrderStatus>().Contains(status))
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["status"] = ["This is not a state of a restaurant's order."] });
        }

        if (await database.RestaurantOfAsync(user, cancellationToken) is not { } restaurantId)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);
        }

        var wanted = Enum.Parse<OrderStatus>(status);
        var matching = database.ReachedRestaurant(restaurantId).Where(order => order.Status == wanted);
        var totalCount = await matching.CountAsync(cancellationToken);
        // The longest waiting order comes first. Elsewhere the newest is the one looked for.
        var sorted = wanted == OrderStatus.AwaitingRestaurant
            ? matching.OrderBy(order => order.ReachedRestaurantAt).ThenBy(order => order.Id)
            : matching.OrderByDescending(order => order.ReachedRestaurantAt).ThenByDescending(order => order.Id);
        var orders = await sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(order => order.Lines)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return TypedResults.Ok(
            new StaffOrderPage([.. orders.Select(StaffOrder.From)], page, pageSize, totalCount));
    }

    public static async Task<Results<Ok<StaffOrder>, ProblemHttpResult>> GetAsync(
        Guid orderId, ClaimsPrincipal user, OrderingDbContext database, CancellationToken cancellationToken)
    {
        if (await database.RestaurantOfAsync(user, cancellationToken) is not { } restaurantId)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);
        }

        var order = await database.ReachedRestaurant(restaurantId)
            .AsNoTracking()
            .Include(candidate => candidate.Lines)
            .SingleOrDefaultAsync(candidate => candidate.Id == orderId, cancellationToken);
        return order is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status404NotFound)
            : TypedResults.Ok(StaffOrder.From(order));
    }

    public static IQueryable<Order> ReachedRestaurant(this OrderingDbContext database, Guid restaurantId) =>
        database.Orders.Where(order => order.RestaurantId == restaurantId && order.ReachedRestaurantAt != null);
}
