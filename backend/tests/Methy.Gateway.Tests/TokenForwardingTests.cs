using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Methy.Gateway.Tests;

public class TokenForwardingTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    private const string Me = "/api/v1/me";
    private const string Restaurants = "/api/v1/restaurants";

    [Fact]
    public async Task The_sessions_access_token_goes_to_a_protected_service_and_nothing_else_of_the_browsers()
    {
        await using var ordering = await FakeService.StartAsync();
        var app = CreateApp("ordering", ordering.Address);
        var cookie = TestSession.Pair(await app.SignInAsync("customer"));
        using var browser = app.CreateBrowser();

        using var response = await browser.SendAsync(
            HttpMethod.Get, Me, $"{cookie}; other=1",
            ("Authorization", "Bearer from-outside"), ("X-XSRF-TOKEN", "anything"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"Bearer {TestSession.AccessToken}", ordering.LastHeaders!.Authorization.ToString());
        Assert.Empty(ordering.LastHeaders.Cookie.ToString());
        Assert.False(ordering.LastHeaders.ContainsKey("X-XSRF-TOKEN"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_public_service_gets_no_token_and_no_cookies(bool signedIn)
    {
        await using var catalog = await FakeService.StartAsync();
        var app = CreateApp("catalog", catalog.Address);
        var cookie = signedIn ? TestSession.Pair(await app.SignInAsync("customer")) : "other=1";
        using var browser = app.CreateBrowser();

        using var response = await browser.SendAsync(
            HttpMethod.Get, Restaurants, cookie, ("Authorization", "Bearer from-outside"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(catalog.LastHeaders!.Authorization.ToString());
        Assert.Empty(catalog.LastHeaders.Cookie.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("__Host-methy-session=forged")]
    public async Task Without_a_session_a_protected_request_is_refused_and_not_passed_on(string? cookie)
    {
        await using var ordering = await FakeService.StartAsync();
        var app = CreateApp("ordering", ordering.Address);
        using var browser = app.CreateBrowser();

        using var response = await browser.SendAsync(
            HttpMethod.Get, Me, cookie, ("Authorization", "Bearer from-outside"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Null(response.Headers.Location);
        Assert.Null(ordering.LastHeaders);
    }

    private WebApplicationFactory<Program> CreateApp(string cluster, string address) =>
        factory.WithWebHostBuilder(builder =>
            builder.UseSetting($"ReverseProxy:Clusters:{cluster}:Destinations:primary:Address", address));
}
