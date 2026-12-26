using System.Security.Claims;
using Methi.Services.Ordering.Customers;
using Methi.Services.Ordering.Data;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.StaffOrders;

/// <summary>Who may handle a restaurant's orders: the role, and an active link to a restaurant.</summary>
public static class StaffAccess
{
    /// <summary>The policy and the role have the same name.</summary>
    public const string Policy = "restaurant-staff";

    public static IServiceCollection AddStaffPolicy(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder().AddPolicy(Policy, policy => policy.RequireRole(Policy));
        return services;
    }

    /// <summary>The restaurant the caller works at, or null if none.</summary>
    public static async Task<Guid?> RestaurantOfAsync(
        this OrderingDbContext database, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var userId = user.Id();
        return await database.Staff
            .Where(staff => staff.UserId == userId && staff.IsActive)
            .Select(staff => (Guid?)staff.RestaurantId)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
