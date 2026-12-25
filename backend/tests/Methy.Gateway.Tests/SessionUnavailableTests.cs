using System.Net;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using StackExchange.Redis;

namespace Methy.Gateway.Tests;

/// <summary>What happens when sessions or Keycloak cannot be reached, or a sign-in goes wrong.</summary>
public class SessionUnavailableTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    private const string Problem = "/sign-in-problem";

    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly FakeKeycloak _keycloak = new();
    private readonly FailingCache _cache = new();

    [Theory]
    [InlineData("/api/v1/session")]
    [InlineData("/api/v1/me")]
    public async Task Without_the_sessions_a_signed_in_user_is_asked_to_try_later(string path)
    {
        await using var app = CreateApp();
        using var browser = app.CreateBrowser();
        var cookie = TestSession.Pair(await app.SignInAsync("customer"));
        _cache.IsDown = true;

        using var response = await browser.SendAsync(HttpMethod.Get, path, cookie);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        _cache.IsDown = false;
        Assert.True(await browser.IsSignedInAsync(cookie));
    }

    [Fact]
    public async Task Without_the_sessions_restaurants_are_still_served()
    {
        await using var catalog = await FakeService.StartAsync();
        await using var app = CreateApp().WithWebHostBuilder(builder =>
            builder.UseSetting("ReverseProxy:Clusters:catalog:Destinations:primary:Address", catalog.Address));
        using var browser = app.CreateBrowser();
        var cookie = TestSession.Pair(await app.SignInAsync("customer"));
        _cache.IsDown = true;

        using var response = await browser.SendAsync(HttpMethod.Get, "/api/v1/restaurants", cookie);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // Saying "signed out" while the session lives on would be worse than saying it did not work.
    [Fact]
    public async Task Without_the_sessions_signing_out_shows_the_problem_page_and_keeps_the_cookie()
    {
        await using var app = CreateApp();
        using var browser = app.CreateBrowser();
        var cookie = TestSession.Pair(await app.SignInAsync("customer"));
        _cache.IsDown = true;

        using var response = await browser.SendAsync(HttpMethod.Post, "/auth/logout", cookie);

        Assert.Equal(Problem, response.Headers.Location?.OriginalString);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task A_sign_in_that_cannot_be_stored_ends_on_the_problem_page()
    {
        await using var app = CreateApp();
        using var browser = app.CreateBrowser();
        var attempt = await StartSignInAsync(browser);
        _keycloak.Nonce = attempt.Nonce;
        _cache.IsDown = true;

        using var response = await browser.SendAsync(
            HttpMethod.Get, $"/signin-oidc?code=abc&state={attempt.State}", attempt.Cookies);

        Assert.Equal(Problem, response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData(false, "code=abc")]
    [InlineData(true, "error=temporarily_unavailable&error_description=authentication_expired")]
    public async Task An_expired_sign_in_attempt_starts_again_once(bool withCookies, string answer)
    {
        await using var app = CreateApp();
        using var browser = app.CreateBrowser();
        var attempt = await StartSignInAsync(browser, "/profile");
        var cookies = withCookies ? attempt.Cookies : null;

        using var first = await browser.SendAsync(
            HttpMethod.Get, $"/signin-oidc?{answer}&state={attempt.State}", cookies);

        Assert.Equal("/auth/login?returnUrl=%2Fprofile", first.Headers.Location?.OriginalString);
        var retried = first.Headers.GetValues("Set-Cookie").Select(TestSession.Pair)
            .Single(cookie => cookie.StartsWith("__Host-methy-retry="));
        using var second = await browser.SendAsync(
            HttpMethod.Get, $"/signin-oidc?{answer}&state={attempt.State}",
            withCookies ? $"{attempt.Cookies}; {retried}" : retried);
        Assert.Equal(Problem, second.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Any_other_failed_sign_in_shows_the_problem_page()
    {
        await using var app = CreateApp();
        using var browser = app.CreateBrowser();
        var attempt = await StartSignInAsync(browser);

        using var response = await browser.SendAsync(
            HttpMethod.Get, $"/signin-oidc?error=access_denied&state={attempt.State}", attempt.Cookies);

        Assert.Equal(Problem, response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("/auth/login")]
    [InlineData("/auth/register")]
    public async Task While_Keycloak_is_unreachable_the_problem_page_is_shown(string path)
    {
        await using var app = CreateApp().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.PostConfigure<OpenIdConnectOptions>(
                OpenIdConnectDefaults.AuthenticationScheme,
                options => options.ConfigurationManager = new UnreachableConfiguration())));
        using var browser = app.CreateBrowser();

        using var response = await browser.SendAsync(HttpMethod.Get, path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(Problem, response.Headers.Location?.OriginalString);
    }

    private WebApplicationFactory<Program> CreateApp() => factory.With(_time, _keycloak, services =>
    {
        services.RemoveAll<IDistributedCache>();
        services.AddSingleton<IDistributedCache>(_cache);
    });

    // What the browser holds after being sent to Keycloak.
    private static async Task<(string State, string Nonce, string Cookies)> StartSignInAsync(
        HttpClient browser, string returnUrl = "/")
    {
        using var challenge = await browser.SendAsync(
            HttpMethod.Get, $"/auth/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
        var query = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query);
        var cookies = challenge.Headers.GetValues("Set-Cookie").Select(TestSession.Pair);
        return (Uri.EscapeDataString(query["state"]!), query["nonce"]!, string.Join("; ", cookies));
    }

    /// <summary>An in-memory cache that can stop answering, as Redis does when it is down.</summary>
    private sealed class FailingCache : IDistributedCache
    {
        private readonly MemoryDistributedCache _inner =
            new(Options.Create(new MemoryDistributedCacheOptions()));

        public bool IsDown { get; set; }

        private MemoryDistributedCache Inner => IsDown
            ? throw new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Redis is down.")
            : _inner;

        public byte[]? Get(string key) => Inner.Get(key);
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Inner.GetAsync(key, token);
        public void Refresh(string key) => Inner.Refresh(key);
        public Task RefreshAsync(string key, CancellationToken token = default) => Inner.RefreshAsync(key, token);
        public void Remove(string key) => Inner.Remove(key);
        public Task RemoveAsync(string key, CancellationToken token = default) => Inner.RemoveAsync(key, token);

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) =>
            Inner.Set(key, value, options);

        public Task SetAsync(
            string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) =>
            Inner.SetAsync(key, value, options, token);
    }

    private sealed class UnreachableConfiguration : IConfigurationManager<OpenIdConnectConfiguration>
    {
        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel) =>
            throw new InvalidOperationException("IDX20803: Unable to obtain configuration.");

        public void RequestRefresh()
        {
        }
    }
}
