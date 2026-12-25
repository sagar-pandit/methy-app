using Microsoft.Extensions.Time.Testing;

namespace Methy.Gateway.Tests;

/// <summary>The two time limits on a session (FR-008).</summary>
public class SessionLifetimeTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly FakeKeycloak _keycloak = new();

    [Fact]
    public async Task A_session_lasts_while_it_is_used_and_ends_after_30_idle_minutes()
    {
        await using var app = factory.With(_time, _keycloak);
        using var browser = app.CreateBrowser();
        var cookie = TestSession.Pair(await app.SignInAsync("customer"));

        for (var use = 0; use < 3; use++)
        {
            _time.Advance(TimeSpan.FromMinutes(29));
            Assert.True(await browser.IsSignedInAsync(cookie));
        }

        _time.Advance(TimeSpan.FromMinutes(31));
        Assert.False(await browser.IsSignedInAsync(cookie));
    }

    [Fact]
    public async Task A_session_ends_10_hours_after_signing_in_however_active_it_is()
    {
        await using var app = factory.With(_time, _keycloak);
        using var browser = app.CreateBrowser();
        var cookie = TestSession.Pair(await app.SignInAsync("customer"));
        var step = TimeSpan.FromMinutes(25);

        for (var age = step; age < TimeSpan.FromHours(10); age += step)
        {
            _time.Advance(step);
            Assert.True(await browser.IsSignedInAsync(cookie), $"Signed out after {age}.");
        }

        _time.Advance(step);
        Assert.False(await browser.IsSignedInAsync(cookie));
    }
}
