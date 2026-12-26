using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Methi.Gateway.Tests;

public class CatalogRouteTests(GatewayFactory factory)
    : IClassFixture<GatewayFactory>
{
    private const string Restaurants = "/api/v1/restaurants";

    [Theory]
    [InlineData(Restaurants + "?page=2&pageSize=5")]
    [InlineData(Restaurants + "/10000000-0000-0000-0000-000000000001")]
    [InlineData("/api/v1/cities")]
    [InlineData("/api/v2/restaurants?cityId=10000000-0000-0000-0000-000000000001")]
    public async Task Path_and_query_reach_Catalog_unchanged(string path)
    {
        await using var catalog = await FakeService.StartAsync();
        using var client = CreateClient(catalog.Address);

        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(path, catalog.LastPath);
    }

    [Fact]
    public async Task The_trace_continues_in_Catalog()
    {
        const string traceId = "0af7651916cd43dd8448eb211c80319c";
        await using var catalog = await FakeService.StartAsync();
        using var client = CreateClient(catalog.Address);
        client.DefaultRequestHeaders.Add("traceparent", $"00-{traceId}-b7ad6b7169203331-01");

        using var response = await client.GetAsync(Restaurants, TestContext.Current.CancellationToken);

        Assert.Contains(traceId, catalog.LastTraceParent);
    }

    [Theory]
    [InlineData("X-Content-Type-Options", "nosniff")]
    [InlineData("Cross-Origin-Resource-Policy", "same-origin")]
    public async Task Each_security_header_appears_once(string header, string value)
    {
        await using var catalog = await FakeService.StartAsync();
        using var client = CreateClient(catalog.Address);

        using var response = await client.GetAsync(Restaurants, TestContext.Current.CancellationToken);

        Assert.Equal(value, Assert.Single(response.Headers.GetValues(header)));
    }

    [Fact]
    public async Task A_stopped_Catalog_gives_502()
    {
        var catalog = await FakeService.StartAsync();
        var address = catalog.Address;
        await catalog.DisposeAsync();
        using var client = CreateClient(address);

        using var response = await client.GetAsync(Restaurants, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_slow_Catalog_gives_504()
    {
        await using var catalog = await FakeService.StartAsync(TimeSpan.FromSeconds(30));
        using var client = CreateClient(catalog.Address, timeout: "00:00:01");

        using var response = await client.GetAsync(Restaurants, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private HttpClient CreateClient(string catalogAddress, string? timeout = null) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ReverseProxy:Clusters:catalog:Destinations:primary:Address", catalogAddress);
            if (timeout is not null)
            {
                builder.UseSetting("ReverseProxy:Clusters:catalog:HttpRequest:ActivityTimeout", timeout);
            }
        }).CreateClient();
}
