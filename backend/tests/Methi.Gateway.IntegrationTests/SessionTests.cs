using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Methi.Gateway.IntegrationTests;

/// <summary>A session over time, against a real Keycloak and Redis (spec.md, Story 4).</summary>
public class SessionTests(SignInStackFixture stack)
{
    // Long enough for the 5-minute access token to need renewing.
    private static readonly TimeSpan NextRenewal = TimeSpan.FromSeconds(280);

    [Fact]
    public async Task A_session_works_on_every_copy_of_the_gateway_and_survives_a_restart()
    {
        string cookie;
        await using (var first = stack.CreateGateway())
        {
            cookie = await SignInAsync(first, "customer@methi.local");
            await using var second = stack.CreateGateway();
            Assert.True((await ReadSessionAsync(second, cookie)).GetProperty("isSignedIn").GetBoolean());
        }

        await using var restarted = stack.CreateGateway();

        Assert.True((await ReadSessionAsync(restarted, cookie)).GetProperty("isSignedIn").GetBoolean());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_disabled_account_or_ended_sessions_sign_the_user_out_at_the_next_renewal(bool disable)
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var gateway = CreateGateway(time);
        var (email, cookie) = await SignInNewAccountAsync(gateway, "customer");

        await (disable ? stack.Admin.DisableAccountAsync(email) : stack.Admin.EndSessionsAsync(email));
        time.Advance(NextRenewal);

        Assert.False((await ReadSessionAsync(gateway, cookie)).GetProperty("isSignedIn").GetBoolean());
    }

    [Fact]
    public async Task A_removed_role_is_gone_at_the_next_renewal()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var gateway = CreateGateway(time);
        var (email, cookie) = await SignInNewAccountAsync(gateway, "customer", "driver");

        await stack.Admin.RemoveRoleAsync(email, "driver");
        time.Advance(NextRenewal);

        var session = await ReadSessionAsync(gateway, cookie);
        Assert.Equal("customer", session.GetProperty("roles").EnumerateArray().Single().GetString());
    }

    private WebApplicationFactory<Program> CreateGateway(TimeProvider time) =>
        stack.CreateGateway(builder => builder.ConfigureTestServices(services => services.AddSingleton(time)));

    private async Task<(string Email, string Cookie)> SignInNewAccountAsync(
        WebApplicationFactory<Program> gateway, params string[] roles)
    {
        var email = $"session-{Guid.NewGuid():N}@methi.local";
        await stack.Admin.CreateAccountAsync(email, roles);
        return (email, await SignInAsync(gateway, email));
    }

    private static async Task<string> SignInAsync(WebApplicationFactory<Program> gateway, string email)
    {
        using var browser = new KeycloakForms(gateway);
        using var landed = await browser.SignInAsync(email, SignInStackFixture.SamplePassword);
        return landed.Headers.GetValues("Set-Cookie")
            .Single(cookie => cookie.StartsWith("__Host-methi-session=")).Split(';')[0];
    }

    private static async Task<JsonElement> ReadSessionAsync(WebApplicationFactory<Program> gateway, string cookie)
    {
        using var client = gateway.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = SignInStackFixture.GatewayAddress,
            HandleCookies = false,
        });
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        return await client.GetFromJsonAsync<JsonElement>("/api/v1/session", TestContext.Current.CancellationToken);
    }
}
