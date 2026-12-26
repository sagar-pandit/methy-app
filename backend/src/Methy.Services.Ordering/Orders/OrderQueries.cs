using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Methy.Services.Ordering.Customers;
using Methy.Services.Ordering.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Methy.Services.Ordering.Orders;

/// <summary>The caller's own orders. Another customer's order is as if it did not exist.</summary>
public static class OrderQueries
{
    public static async Task<OrderPage> ListAsync(
        ClaimsPrincipal user,
        OrderingDbContext database,
        CancellationToken cancellationToken,
        [Range(1, 10_000)] int page = 1,
        [Range(1, 50)] int pageSize = 20)
    {
        var customerId = user.Id();
        var own = database.Orders.AsNoTracking().Where(order => order.CustomerId == customerId);
        var totalCount = await own.CountAsync(cancellationToken);
        var orders = await own
            .OrderByDescending(order => order.PlacedAt)
            .ThenByDescending(order => order.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        var items = orders.Select(order => new OrderSummary(
            order.Id, order.RestaurantName, order.Total, order.PlacedAt, order.Status.ToString()));
        return new OrderPage([.. items], page, pageSize, totalCount);
    }

    public static async Task<Results<Ok<OrderDetails>, ProblemHttpResult>> GetAsync(
        Guid orderId, ClaimsPrincipal user, OrderingDbContext database, CancellationToken cancellationToken)
    {
        var customerId = user.Id();
        var order = await database.Orders
            .AsNoTracking()
            .Include(candidate => candidate.Lines)
            .SingleOrDefaultAsync(
                candidate => candidate.Id == orderId && candidate.CustomerId == customerId, cancellationToken);
        return order is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status404NotFound)
            : TypedResults.Ok(ToDetails(order));
    }

    private static OrderDetails ToDetails(Order order) => new(
        order.Id,
        order.RestaurantName,
        order.Total,
        order.PlacedAt,
        order.Status.ToString(),
        [.. order.Lines
            .OrderBy(line => line.Name)
            .Select(line => new OrderItemDetails(line.Name, line.UnitPrice, line.Quantity))],
        new Baskets.DeliveryDetails(order.AddressLine, order.City, order.Pincode, order.Phone),
        order.CancellationReason?.ToString(),
        order.PaymentReleasedAt is not null);
}
