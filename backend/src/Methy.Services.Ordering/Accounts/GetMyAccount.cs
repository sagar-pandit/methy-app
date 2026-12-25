using System.Security.Claims;

namespace Methy.Services.Ordering.Accounts;

public record Account(string Name, string Email, IReadOnlyList<string> Roles);

/// <summary><c>GET /api/v1/me</c>: the caller's own details, read from the validated access token.</summary>
public static class GetMyAccount
{
    public static void MapGetMyAccount(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/v1/me", Handle).RequireAuthorization();

    private static Account Handle(ClaimsPrincipal user) => new(
        user.FindFirstValue("name")!,
        user.FindFirstValue("email")!,
        [.. user.FindAll("roles").Select(claim => claim.Value)]);
}
