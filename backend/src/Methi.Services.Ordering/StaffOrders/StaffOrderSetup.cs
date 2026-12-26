using System.Security.Claims;

namespace Methi.Services.Ordering.StaffOrders;

/// <summary><c>/api/v1/staff/orders</c>: a restaurant's orders, for its staff.</summary>
public static class StaffOrderSetup
{
    public static void AddStaffOrders(this IHostApplicationBuilder builder)
    {
        builder.Services.AddStaffPolicy();
        builder.Services.AddScoped<AnswerOrder>();
    }

    public static void MapStaffOrders(this IEndpointRouteBuilder app)
    {
        var orders = app.MapGroup("/api/v1/staff/orders").RequireAuthorization(StaffAccess.Policy);
        orders.MapGet("", StaffOrderQueries.ListAsync);
        orders.MapGet("/{orderId:guid}", StaffOrderQueries.GetAsync);
        orders.MapPost("/{orderId:guid}/accept", (
            Guid orderId, ClaimsPrincipal user, AnswerOrder answer, CancellationToken cancellationToken) =>
            answer.AcceptAsync(orderId, user, cancellationToken));
        orders.MapPost("/{orderId:guid}/reject", (
            Guid orderId, ClaimsPrincipal user, AnswerOrder answer, CancellationToken cancellationToken) =>
            answer.RejectAsync(orderId, user, cancellationToken));
        orders.MapPost("/{orderId:guid}/ready", (
            Guid orderId, ClaimsPrincipal user, AnswerOrder answer, CancellationToken cancellationToken) =>
            answer.ReadyAsync(orderId, user, cancellationToken));
    }
}
