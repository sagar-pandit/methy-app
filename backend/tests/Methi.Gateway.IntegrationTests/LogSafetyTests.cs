using Methi.Tests;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Methi.Gateway.IntegrationTests;

public class LogSafetyTests(SignInStackFixture stack)
{
    [Fact]
    public async Task No_password_token_or_session_key_is_logged()
    {
        var logs = new RecordedLogs();
        await using var gateway = CreateGateway(logs);
        using var browser = new KeycloakForms(gateway);

        using var answer = await browser.PostSignInAsync(
            await browser.StartSignInAsync(), "admin@methi.local", SignInStackFixture.SamplePassword);
        using var landed = await browser.ReturnToGatewayAsync(answer);
        var cookie = landed.Headers.GetValues("Set-Cookie")
            .Single(value => value.StartsWith("__Host-methi-session=")).Split(';')[0].Split('=', 2)[1];
        var secrets = await ReadSessionSecretsAsync(gateway, cookie);
        await UseAndSignOutAsync(browser);

        secrets.Add("password", SignInStackFixture.SamplePassword);
        secrets.Add("client secret", "integration-client-secret");
        secrets.Add("session cookie", cookie);
        var code = answer.Headers.Location!.Query.Split('&').Single(part => part.TrimStart('?').StartsWith("code="));
        secrets.Add("authorisation code", code.Split('=')[1]);
        var found = secrets.Where(secret => logs.Entries.Any(entry => entry.Text.Contains(secret.Value)));
        var places = logs.Entries
            .SelectMany(entry => secrets.Where(secret => entry.Text.Contains(secret.Value))
                .Select(secret => $"{secret.Key} in {entry.Category}"));
        Assert.Empty(places.Distinct());
        Assert.Contains(logs.Entries, entry => entry.Category == "Methi.SignIn" && entry.Text.Contains("signed in"));
        Assert.Contains(logs.Entries, entry => entry.Category == "Methi.SignIn" && entry.Text.Contains("signed out"));
    }

    private WebApplicationFactory<Program> CreateGateway(RecordedLogs logs) => stack.CreateGateway(builder =>
    {
        // Nothing listens here, so the protected request fails in the gateway, which logs that too.
        builder.UseSetting("ReverseProxy:Clusters:ordering:Destinations:primary:Address", "http://127.0.0.1:1");
        builder.ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(logs));
    });

    // What the server holds for this session: its key and its three tokens.
    private static async Task<Dictionary<string, string>> ReadSessionSecretsAsync(
        WebApplicationFactory<Program> gateway, string cookie)
    {
        var options = gateway.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var key = options.TicketDataFormat.Unprotect(cookie)!.Principal.Claims.Single().Value;
        var stored = await gateway.Services.GetRequiredService<IDistributedCache>()
            .GetAsync(key, TestContext.Current.CancellationToken);
        var session = TicketSerializer.Default.Deserialize(stored!)!;
        return new Dictionary<string, string>
        {
            ["session key"] = key,
            ["access token"] = session.Properties.GetTokenValue("access_token")!,
            ["refresh token"] = session.Properties.GetTokenValue("refresh_token")!,
            ["ID token"] = session.Properties.GetTokenValue("id_token")!,
        };
    }

    private static async Task UseAndSignOutAsync(KeycloakForms browser)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var session = await browser.Gateway.GetAsync("/api/v1/session", cancellationToken);
        using var account = await browser.Gateway.GetAsync("/api/v1/me", cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/logout");
        request.Headers.Add("X-XSRF-TOKEN", session.Headers.GetValues("Set-Cookie")
            .Single(value => value.StartsWith("XSRF-TOKEN=")).Split(';')[0].Split('=', 2)[1]);
        using var signOut = await browser.Gateway.SendAsync(request, cancellationToken);
    }
}
