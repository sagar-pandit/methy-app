using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using Methy.Tests;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Methy.Shared.Tests;

public sealed class AuthenticationExtensionsTests
{
    private readonly RecordedLogs _logs = new();

    [Fact]
    public async Task A_good_token_is_accepted_and_its_claims_keep_their_names()
    {
        await using var app = await StartAsync();

        using var response = await GetAsync(app, "/protected", TestTokens.Create(roles: ["customer"]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "0b6f7a1e-0000-4000-8000-000000000001|Asha Rao|customer@methy.local|True",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("not a token")]
    [InlineData("forged")]
    [InlineData("expired")]
    [InlineData("wrong issuer")]
    [InlineData("wrong audience")]
    public async Task Any_other_token_is_refused_and_logged(string kind)
    {
        await using var app = await StartAsync();
        var token = BadToken(kind);

        using var response = await GetAsync(app, "/protected", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        AssertRefusalLogged(401, "/protected", token);
    }

    [Fact]
    public async Task A_missing_role_is_refused_and_logged()
    {
        await using var app = await StartAsync();
        var token = TestTokens.Create(roles: ["customer"]);

        using var response = await GetAsync(app, "/admins", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        AssertRefusalLogged(403, "/admins", token);
    }

    private static string? BadToken(string kind) => kind switch
    {
        "not a token" => "abc.def.ghi",
        "forged" => TestTokens.Create(key: new RsaSecurityKey(RSA.Create(2048)) { KeyId = "test" }),
        // Just beyond the 30 seconds that clocks may differ by.
        "expired" => TestTokens.Create(expiresIn: TimeSpan.FromSeconds(-45)),
        "wrong issuer" => TestTokens.Create(issuer: "https://localhost:8443/realms/master"),
        "wrong audience" => TestTokens.Create(audience: "methy-gateway"),
        _ => null,
    };

    private void AssertRefusalLogged(int status, string path, string? token)
    {
        var entry = Assert.Single(_logs.Entries, entry => entry.Category == "Methy.Authentication");
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(status, entry.Values["StatusCode"]);
        Assert.Equal(path, entry.Values["Path"]?.ToString());
        Assert.NotEmpty(entry.Values["TraceId"]!.ToString()!);
        if (token is not null)
        {
            Assert.DoesNotContain(_logs.Entries, logged => logged.Text.Contains(token));
        }
    }

    private async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders().AddProvider(_logs);
        builder.Configuration["Jwt:Issuer"] = TestTokens.Issuer;
        builder.Configuration["Jwt:Audience"] = TestTokens.Audience;
        builder.Configuration["Jwt:MetadataAddress"] = "http://keycloak.invalid/metadata";
        builder.AddMethyAuthentication();
        builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, TestTokens.Trust);
        var app = builder.Build();
        app.MapGet("/protected", (ClaimsPrincipal user) =>
            $"{user.FindFirstValue("sub")}|{user.Identity!.Name}|{user.FindFirstValue("email")}|{user.IsInRole("customer")}")
            .RequireAuthorization();
        app.MapGet("/admins", () => "admin").RequireAuthorization(policy => policy.RequireRole("admin"));
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static async Task<HttpResponseMessage> GetAsync(WebApplication app, string path, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        return await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);
    }
}
