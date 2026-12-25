using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Methy.Gateway.Tests;

/// <summary>The routes to Ordering need a session, and changes need the token against forged requests.</summary>
public class OrderingRouteTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    private const string Basket = "/api/v1/basket";
    private const string Item = Basket + "/items/20000000-0000-0000-0000-000000000001";
    private const string Orders = "/api/v1/orders";

    [Theory]
    [InlineData(Basket)]
    [InlineData(Orders + "?page=2")]
    [InlineData(Orders + "/30000000-0000-0000-0000-000000000001")]
    public async Task A_signed_in_caller_reaches_Ordering_with_their_token(string path)
    {
        await using var ordering = await FakeService.StartAsync();
        var app = CreateApp(ordering.Address);
        var cookie = TestSession.Pair(await app.SignInAsync("customer"));
        using var browser = app.CreateBrowser();

        using var response = await browser.SendAsync(HttpMethod.Get, path, cookie);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(path, ordering.LastPath);
        Assert.Equal($"Bearer {TestSession.AccessToken}", ordering.LastHeaders!.Authorization.ToString());
    }

    [Theory]
    [InlineData(Basket)]
    [InlineData(Orders + "?page=2")]
    [InlineData(Orders + "/30000000-0000-0000-0000-000000000001")]
    public async Task A_visitor_is_refused(string path)
    {
        await using var ordering = await FakeService.StartAsync();
        using var browser = CreateApp(ordering.Address).CreateBrowser();

        using var response = await browser.SendAsync(HttpMethod.Get, path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(ordering.LastHeaders);
    }

    [Theory]
    [InlineData("PUT", Item)]
    [InlineData("DELETE", Item)]
    [InlineData("POST", Orders)]
    public async Task A_change_without_the_token_against_forged_requests_is_refused(string method, string path)
    {
        await using var ordering = await FakeService.StartAsync();
        var app = CreateApp(ordering.Address);
        var cookie = TestSession.Pair(await app.SignInAsync("customer"));
        using var browser = app.CreateBrowser();

        using var response = await browser.SendAsync(new HttpMethod(method), path, cookie);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(ordering.LastHeaders);
    }

    private WebApplicationFactory<Program> CreateApp(string address) =>
        factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ReverseProxy:Clusters:ordering:Destinations:primary:Address", address));
}
