using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Methi.Gateway.Tests;

/// <summary>The routes to Ordering need a session, and changes need the token against forged requests.</summary>
public class OrderingRouteTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    private const string Basket = "/api/v1/basket";
    private const string Item = Basket + "/items/20000000-0000-0000-0000-000000000001";
    private const string Orders = "/api/v1/orders";
    private const string StaffOrders = "/api/v1/staff/orders";

    [Theory]
    [InlineData(Basket)]
    [InlineData(Orders + "?page=2")]
    [InlineData(Orders + "/30000000-0000-0000-0000-000000000001")]
    [InlineData(StaffOrders + "?status=Ready")]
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
    [InlineData(StaffOrders + "?status=Ready")]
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
    [InlineData("POST", StaffOrders + "/30000000-0000-0000-0000-000000000001/accept")]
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

    [Theory]
    [InlineData("/api/v1/admin/catalog/republish")]
    [InlineData("/api/v1/staff/restaurant")]
    [InlineData("/api/v1/staff/restaurant/menu-items/30000000-0000-0000-0000-000000000001")]
    public async Task Management_goes_to_Catalog_with_the_callers_token(string path)
    {
        await using var catalog = await FakeService.StartAsync();
        var app = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ReverseProxy:Clusters:catalog:Destinations:primary:Address", catalog.Address));
        using var browser = app.CreateBrowser();
        using var visitor = await browser.SendAsync(HttpMethod.Get, path);
        var cookie = TestSession.Pair(await app.SignInAsync("admin"));

        using var response = await browser.SendAsync(HttpMethod.Get, path, cookie);

        Assert.Equal(HttpStatusCode.Unauthorized, visitor.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"Bearer {TestSession.AccessToken}", catalog.LastHeaders!.Authorization.ToString());
        Assert.Equal(path, catalog.LastPath);
    }

    private WebApplicationFactory<Program> CreateApp(string address) =>
        factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ReverseProxy:Clusters:ordering:Destinations:primary:Address", address));
}
