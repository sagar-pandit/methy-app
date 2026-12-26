using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Internal;
using Microsoft.Extensions.Time.Testing;

namespace Methi.Gateway.Tests;

/// <summary>A gateway with a clock that the test moves and a token endpoint that the test controls.</summary>
public static class TestApp
{
    public static WebApplicationFactory<Program> With(
        this GatewayFactory factory, FakeTimeProvider time, FakeKeycloak keycloak,
        Action<IServiceCollection>? more = null) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(time);
            services.RemoveAll<IDistributedCache>();
            // The sessions expire by the same clock.
            services.AddDistributedMemoryCache(cache => cache.Clock = new CacheClock(time));
            services.PostConfigure<OpenIdConnectOptions>(
                OpenIdConnectDefaults.AuthenticationScheme,
                options => options.Backchannel = new HttpClient(keycloak));
            more?.Invoke(services);
        }));

    public static async Task<bool> IsSignedInAsync(this HttpClient browser, string cookie)
    {
        using var response = await browser.SendAsync(HttpMethod.Get, "/api/v1/session", cookie);
        var session = await response.EnsureSuccessStatusCode().Content
            .ReadAsStringAsync(TestContext.Current.CancellationToken);
        return session.Contains("\"isSignedIn\":true");
    }

    private sealed class CacheClock(TimeProvider time) : ISystemClock
    {
        public DateTimeOffset UtcNow => time.GetUtcNow();
    }
}
