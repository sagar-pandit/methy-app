using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Methi.Gateway.Auth;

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
        routes.MapGet("/auth/register", Register);
        routes.MapPost("/auth/logout", SignOut);
        routes.MapGet("/api/v1/session", GetSession);
    }

    private static Task<IResult> SignIn(HttpContext context, string? returnUrl) => AskKeycloak(context, returnUrl);

    // Keycloak shows its registration page, and signs the new customer in when it succeeds (R1).
    private static Task<IResult> Register(HttpContext context, string? returnUrl) =>
        AskKeycloak(context, returnUrl, prompt: "create");

    // The challenge talks to Keycloak before redirecting, so it fails when Keycloak cannot be reached.
    private static async Task<IResult> AskKeycloak(HttpContext context, string? returnUrl, string? prompt = null)
    {
        var properties = new OpenIdConnectChallengeProperties
        {
            RedirectUri = ReturnUrl.InApp(returnUrl),
            Prompt = prompt,
        };
        try
        {
            await context.ChallengeAsync(OpenIdConnectDefaults.AuthenticationScheme, properties);
            return Results.Empty;
        }
        catch (Exception exception) when (exception
            is HttpRequestException or IOException or OperationCanceledException
            or InvalidOperationException or OpenIdConnectProtocolException)
        {
            SignInEvents.SignInFailed(context, exception);
            return Results.Redirect(SignInUnavailable.ProblemPage);
        }
    }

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
