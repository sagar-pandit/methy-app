using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Methi.Gateway.Tests;

public class RateLimitTests(GatewayFactory factory)
    : IClassFixture<GatewayFactory>
{
    private const string Restaurants = "/api/v1/restaurants";

    [Fact]
    public async Task The_request_after_120_gives_429_with_the_wait()
    {
        await using var catalog = await FakeService.StartAsync();
        using var client = CreateApp(catalog.Address).CreateClient();
        for (var request = 1; request <= 120; request++)
        {
            Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(client, Restaurants));
        }

        using var response = await client.GetAsync(Restaurants, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(60), response.Headers.RetryAfter?.Delta);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var problem = JsonDocument.Parse(body);
        Assert.Equal(429, problem.RootElement.GetProperty("status").GetInt32());
        Assert.NotEmpty(problem.RootElement.GetProperty("title").GetString()!);
        Assert.NotEmpty(problem.RootElement.GetProperty("traceId").GetString()!);
    }

    [Fact]
    public async Task The_list_of_a_citys_restaurants_is_limited_too()
    {
        await using var catalog = await FakeService.StartAsync();
        using var client = CreateApp(catalog.Address, permitLimit: 1).CreateClient();
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(client, "/api/v2/restaurants"));

        Assert.Equal(HttpStatusCode.TooManyRequests, await GetStatusAsync(client, "/api/v2/restaurants"));
    }

    [Fact]
    public async Task The_limit_and_window_follow_configuration()
    {
        await using var catalog = await FakeService.StartAsync();
        using var client = CreateApp(catalog.Address, permitLimit: 2, window: "00:00:30").CreateClient();
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(client, Restaurants));
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(client, Restaurants));

        using var response = await client.GetAsync(Restaurants, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(30), response.Headers.RetryAfter?.Delta);
    }

    [Fact]
    public async Task Each_network_address_has_its_own_limit()
    {
        await using var catalog = await FakeService.StartAsync();
        var app = CreateApp(catalog.Address, permitLimit: 1);

        Assert.Equal(StatusCodes.Status200OK, await GetStatusFromAsync(app, "10.0.0.1"));
        Assert.Equal(StatusCodes.Status429TooManyRequests, await GetStatusFromAsync(app, "10.0.0.1"));
        Assert.Equal(StatusCodes.Status200OK, await GetStatusFromAsync(app, "10.0.0.2"));
    }

    [Fact]
    public async Task Health_is_never_limited()
    {
        await using var catalog = await FakeService.StartAsync();
        using var client = CreateApp(catalog.Address, permitLimit: 1).CreateClient();
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(client, Restaurants));
        Assert.Equal(HttpStatusCode.TooManyRequests, await GetStatusAsync(client, Restaurants));

        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(client, "/health"));
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(client, "/health"));
    }

    private static async Task<HttpStatusCode> GetStatusAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    private static async Task<int> GetStatusFromAsync(WebApplicationFactory<Program> app, string address)
    {
        var context = await app.Server.SendAsync(
            request =>
            {
                request.Request.Method = HttpMethods.Get;
                request.Request.Scheme = Uri.UriSchemeHttps;
                request.Request.Path = Restaurants;
                request.Connection.RemoteIpAddress = IPAddress.Parse(address);
            },
            TestContext.Current.CancellationToken);
        return context.Response.StatusCode;
    }

    private WebApplicationFactory<Program> CreateApp(
        string catalogAddress, int? permitLimit = null, string? window = null) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ReverseProxy:Clusters:catalog:Destinations:primary:Address", catalogAddress);
            if (permitLimit is not null)
            {
                builder.UseSetting("RateLimit:PermitLimit", $"{permitLimit}");
            }

            if (window is not null)
            {
                builder.UseSetting("RateLimit:Window", window);
            }
        });
}
