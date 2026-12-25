using System.Security.Claims;

namespace Methy.Services.Ordering.Customers;

/// <summary>Who may have a basket and place orders, and how they are told apart.</summary>
public static class Customer
{
    /// <summary>The policy and the role have the same name.</summary>
    public const string Policy = "customer";

    public static string Id(this ClaimsPrincipal user) => user.FindFirstValue("sub")!;

    public static IServiceCollection AddCustomerPolicy(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder().AddPolicy(Policy, policy => policy.RequireRole(Policy));
        return services;
    }
}
