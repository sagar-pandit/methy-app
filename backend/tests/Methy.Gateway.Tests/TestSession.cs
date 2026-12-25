using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Methy.Gateway.Tests;

/// <summary>A browser that has signed in, without Keycloak.</summary>
public static class TestSession
{
    public const string AccessToken = "test-access-token";
    public const string RefreshToken = "test-refresh-token";
    public const string IdToken = "test-id-token";

    public static HttpClient CreateBrowser(this WebApplicationFactory<Program> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false,
        });

    /// <summary>Signs in as the OpenID Connect handler does, and returns the whole Set-Cookie header.</summary>
    public static async Task<string> SignInAsync(this WebApplicationFactory<Program> app, params string[] roles)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Scheme = Uri.UriSchemeHttps;
        context.Request.Host = new HostString("localhost");
        var time = scope.ServiceProvider.GetService<TimeProvider>() ?? TimeProvider.System;
        var expires = time.GetUtcNow().AddMinutes(5).ToString("o", CultureInfo.InvariantCulture);
        var properties = new AuthenticationProperties();
        properties.StoreTokens(
        [
            new AuthenticationToken { Name = "access_token", Value = AccessToken },
            new AuthenticationToken { Name = "refresh_token", Value = RefreshToken },
            new AuthenticationToken { Name = "id_token", Value = IdToken },
            new AuthenticationToken { Name = "expires_at", Value = expires },
        ]);
        await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, User(roles), properties);
        return context.Response.Headers.SetCookie.ToString();
    }

    /// <summary>The name and value of a Set-Cookie header, as the browser would send them back.</summary>
    public static string Pair(string setCookie) => setCookie.Split(';')[0];

    public static async Task<HttpResponseMessage> SendAsync(
        this HttpClient browser, HttpMethod method, string path, string? cookie = null,
        params (string Name, string Value)[] headers)
    {
        using var request = new HttpRequestMessage(method, path);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        foreach (var (name, value) in headers)
        {
            request.Headers.Add(name, value);
        }

        return await browser.SendAsync(request, TestContext.Current.CancellationToken);
    }

    // "sid" stands for the many claims of an ID token that a session does not need.
    private static ClaimsPrincipal User(string[] roles) => new(new ClaimsIdentity(
        [
            new Claim("sub", "0b6f7a1e-0000-4000-8000-000000000001"),
            new Claim("name", "Asha Rao"),
            new Claim("email", "customer@methy.local"),
            new Claim("sid", "9a1c"),
            .. roles.Select(role => new Claim("roles", role)),
        ],
        "test", "name", "roles"));
}
