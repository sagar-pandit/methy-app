using System.Net;
using Microsoft.AspNetCore.Http;

namespace Methi.Gateway.Tests;

public class HttpsTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    private const int InternalPort = 8080;
    private const int RedirectPort = 8081;

    [Theory]
    [InlineData("/", "")]
    [InlineData("/profile", "")]
    [InlineData("/api/v1/restaurants", "?page=2")]
    [InlineData("/auth/login", "?returnUrl=%2Forders")]
    public async Task Plain_HTTP_is_redirected_to_HTTPS_with_no_content(string path, string query)
    {
        var context = await SendAsync("http", "localhost", RedirectPort, path, query);

        Assert.Equal(StatusCodes.Status308PermanentRedirect, context.Response.StatusCode);
        Assert.Equal($"https://localhost:5001{path}{query}", context.Response.Headers.Location);
        Assert.Empty(await new StreamReader(context.Response.Body).ReadToEndAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/metrics")]
    public async Task Probes_and_scrapes_may_use_plain_HTTP_on_the_internal_port(string path)
    {
        var context = await SendAsync("http", "methi-gateway", InternalPort, path);

        Assert.Equal((int)HttpStatusCode.OK, context.Response.StatusCode);
    }

    [Theory]
    [InlineData("/health", RedirectPort)]
    [InlineData("/metrics", RedirectPort)]
    [InlineData("/api/v1/restaurants", InternalPort)]
    public async Task Nothing_else_is_answered_over_plain_HTTP(string path, int port)
    {
        var context = await SendAsync("http", "localhost", port, path);

        Assert.Equal(StatusCodes.Status308PermanentRedirect, context.Response.StatusCode);
    }

    [Fact]
    public async Task HSTS_is_sent_to_hosts_other_than_localhost()
    {
        var other = await SendAsync("https", "methi.example", 8443, "/health");
        var local = await SendAsync("https", "localhost", 8443, "/health");

        Assert.StartsWith("max-age=", other.Response.Headers.StrictTransportSecurity.ToString());
        Assert.Empty(local.Response.Headers.StrictTransportSecurity.ToString());
    }

    private Task<HttpContext> SendAsync(string scheme, string host, int port, string path, string query = "") =>
        factory.Server.SendAsync(
            context =>
            {
                context.Request.Method = HttpMethods.Get;
                context.Request.Scheme = scheme;
                context.Request.Host = new HostString(host, port);
                context.Request.Path = path;
                context.Request.QueryString = new QueryString(query);
                context.Connection.LocalPort = port;
            },
            TestContext.Current.CancellationToken);
}
