using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Methi.Gateway.Auth;

public enum Renewal
{
    NotDue,
    Renewed,

    /// <summary>Keycloak no longer accepts the session: it ended, or the account is disabled.</summary>
    Refused,

    /// <summary>Keycloak gave no usable answer, so nothing is known about the session.</summary>
    Unavailable,
}

/// <summary>
/// Exchanges the refresh token for new tokens shortly before the access token expires, so that
/// changes to the account reach a signed-in user within minutes (research.md, R4).
/// </summary>
public static class TokenRenewal
{
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(30);

    public static async Task<Renewal> RenewIfDueAsync(CookieValidatePrincipalContext context)
    {
        var now = context.Options.TimeProvider!.GetUtcNow();
        if (!IsDue(context.Properties, now))
        {
            return Renewal.NotDue;
        }

        var keycloak = context.HttpContext.RequestServices
            .GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);
        try
        {
            return await RenewAsync(context, keycloak, now);
        }
        catch (Exception exception) when (exception
            is HttpRequestException or IOException or OperationCanceledException
            or InvalidOperationException or ArgumentException)
        {
            return Renewal.Unavailable;
        }
    }

    private static bool IsDue(AuthenticationProperties session, DateTimeOffset now) =>
        DateTimeOffset.TryParse(
            session.GetTokenValue("expires_at"), CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var expires)
        && expires - now <= Margin;

    private static async Task<Renewal> RenewAsync(
        CookieValidatePrincipalContext context, OpenIdConnectOptions keycloak, DateTimeOffset now)
    {
        var cancellation = context.HttpContext.RequestAborted;
        var configuration = await keycloak.ConfigurationManager!.GetConfigurationAsync(cancellation);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = context.Properties.GetTokenValue("refresh_token")!,
            ["client_id"] = keycloak.ClientId!,
            ["client_secret"] = keycloak.ClientSecret ?? "",
        });
        using var response = await keycloak.Backchannel.PostAsync(configuration.TokenEndpoint, form, cancellation);
        var answer = new OpenIdConnectMessage(await response.Content.ReadAsStringAsync(cancellation));
        if (!response.IsSuccessStatusCode)
        {
            return answer.Error == "invalid_grant" ? Renewal.Refused : Renewal.Unavailable;
        }

        if (await ReadUserAsync(keycloak, configuration, answer.IdToken) is not { } user)
        {
            return Renewal.Unavailable;
        }

        Keep(context, user, answer, now);
        return Renewal.Renewed;
    }

    // The new ID token is checked as the first one was.
    private static async Task<ClaimsPrincipal?> ReadUserAsync(
        OpenIdConnectOptions keycloak, OpenIdConnectConfiguration configuration, string idToken)
    {
        var expected = keycloak.TokenValidationParameters.Clone();
        expected.ValidAudience = keycloak.ClientId;
        expected.ValidIssuer = configuration.Issuer;
        expected.IssuerSigningKeys = configuration.SigningKeys;
        var result = await keycloak.TokenHandler.ValidateTokenAsync(idToken, expected);
        return result.IsValid ? SignInSetup.SessionUser(new ClaimsPrincipal(result.ClaimsIdentity)) : null;
    }

    private static void Keep(
        CookieValidatePrincipalContext context, ClaimsPrincipal user, OpenIdConnectMessage answer,
        DateTimeOffset now)
    {
        var expires = now.AddSeconds(int.Parse(answer.ExpiresIn, CultureInfo.InvariantCulture));
        context.Properties.UpdateTokenValue("access_token", answer.AccessToken);
        context.Properties.UpdateTokenValue("refresh_token", answer.RefreshToken);
        context.Properties.UpdateTokenValue("id_token", answer.IdToken);
        context.Properties.UpdateTokenValue("expires_at", expires.ToString("o", CultureInfo.InvariantCulture));
        context.ReplacePrincipal(user);
        // Saves the session.
        context.ShouldRenew = true;
    }
}
