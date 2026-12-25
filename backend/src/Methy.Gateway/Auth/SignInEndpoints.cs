using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace Methy.Gateway.Auth;

/// <summary>Who is signed in. The name and roles are left out when nobody is.</summary>
public record SessionDetails(
    bool IsSignedIn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Roles = null);

/// <summary>Signing in and out, and the current session, as in <c>api/gateway.openapi.yml</c>.</summary>
public static class SignInEndpoints
{
    public static void MapSignIn(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/auth/login", SignIn);
        routes.MapPost("/auth/logout", SignOut);
        routes.MapGet("/api/v1/session", GetSession);
    }

    private static IResult SignIn(string? returnUrl) => Results.Challenge(
        new AuthenticationProperties { RedirectUri = ReturnUrl.InApp(returnUrl) },
        [OpenIdConnectDefaults.AuthenticationScheme]);

    // Ends the session here, then sends the browser to Keycloak to end its session there (R5).
    private static IResult SignOut(ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true
        ? Results.SignOut(
            new AuthenticationProperties { RedirectUri = "/" },
            [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme])
        : Results.Redirect("/");

    private static SessionDetails GetSession(HttpContext context, IAntiforgery antiforgery)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            return new SessionDetails(false);
        }

        antiforgery.SendRequestToken(context);
        return new SessionDetails(
            true, user.Identity.Name, [.. user.FindAll("roles").Select(claim => claim.Value)]);
    }
}
