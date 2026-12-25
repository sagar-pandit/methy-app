using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Methy.Gateway.Tests;

public class SessionStoreTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    private const string SessionKeyClaim = "Microsoft.AspNetCore.Authentication.Cookies-SessionId";

    [Fact]
    public async Task The_cookie_lasts_as_long_as_the_browser_and_scripts_cannot_read_it()
    {
        var cookie = (await factory.SignInAsync("customer")).ToLowerInvariant();

        Assert.StartsWith("__host-methy-session=", cookie);
        Assert.Contains("; path=/", cookie);
        Assert.Contains("; secure", cookie);
        Assert.Contains("; samesite=lax", cookie);
        Assert.Contains("; httponly", cookie);
        Assert.DoesNotContain("expires=", cookie);
        Assert.DoesNotContain("max-age=", cookie);
        Assert.DoesNotContain("domain=", cookie);
    }

    [Fact]
    public async Task The_cookie_carries_only_the_session_key()
    {
        var ticket = ReadCookie(await factory.SignInAsync("customer"));

        Assert.Equal(SessionKeyClaim, Assert.Single(ticket.Principal.Claims).Type);
        Assert.Empty(ticket.Properties.GetTokens());
    }

    [Fact]
    public async Task The_claims_and_tokens_stay_on_the_server()
    {
        var key = ReadCookie(await factory.SignInAsync("customer", "driver")).Principal.FindFirst(SessionKeyClaim)!.Value;

        var stored = await factory.Services.GetRequiredService<IDistributedCache>()
            .GetAsync(key, TestContext.Current.CancellationToken);
        var session = TicketSerializer.Default.Deserialize(stored!)!;

        Assert.Equal(
            ["email", "name", "roles", "roles", "sub"], session.Principal.Claims.Select(claim => claim.Type).Order());
        Assert.True(session.Principal.IsInRole("driver"));
        Assert.Equal(TestSession.AccessToken, session.Properties.GetTokenValue("access_token"));
        Assert.Equal(TestSession.RefreshToken, session.Properties.GetTokenValue("refresh_token"));
        Assert.Equal(TestSession.IdToken, session.Properties.GetTokenValue("id_token"));
    }

    private AuthenticationTicket ReadCookie(string setCookie)
    {
        var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        return options.TicketDataFormat.Unprotect(TestSession.Pair(setCookie).Split('=', 2)[1])!;
    }
}
