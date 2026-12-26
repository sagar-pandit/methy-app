using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Methi.Gateway.Tests;

public sealed class AppHostingTests : IClassFixture<GatewayFactory>, IDisposable
{
    private const string Page = "<!doctype html><title>Methi</title><app-root></app-root>";

    private readonly string _webRoot = Directory.CreateTempSubdirectory("methi-web").FullName;
    private readonly WebApplicationFactory<Program> _app;

    public AppHostingTests(GatewayFactory factory)
    {
        File.WriteAllText(Path.Combine(_webRoot, "index.html"), Page);
        File.WriteAllText(Path.Combine(_webRoot, "main.js"), "// app");
        _app = factory.WithWebHostBuilder(builder => builder.UseSetting(WebHostDefaults.WebRootKey, _webRoot));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/profile")]
    [InlineData("/restaurants/10000000-0000-0000-0000-000000000001")]
    public async Task Paths_of_the_app_return_its_page(string path)
    {
        using var response = await GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Page, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Files_of_the_app_are_served()
    {
        using var response = await GetAsync("/main.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/javascript", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/api/v1/unknown")]
    [InlineData("/api")]
    [InlineData("/auth/unknown")]
    public async Task Unknown_api_and_auth_paths_are_not_found(string path)
    {
        using var response = await GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/profile")]
    public async Task The_page_limits_what_it_may_load_and_where_forms_may_go(string path)
    {
        using var response = await GetAsync(path);

        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("default-src 'self'", policy);
        Assert.Contains("object-src 'none'", policy);
        Assert.Contains("base-uri 'self'", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.Contains("form-action 'self' https://localhost:8443", policy);
        Assert.DoesNotContain("script-src 'self' 'unsafe", policy);
    }

    [Fact]
    public async Task The_page_is_kept_apart_from_other_sites_and_gets_no_device_features()
    {
        using var response = await GetAsync("/");

        Assert.Equal("same-origin", Header(response, "Cross-Origin-Opener-Policy"));
        Assert.Equal("require-corp", Header(response, "Cross-Origin-Embedder-Policy"));
        Assert.Equal("camera=(), geolocation=(), microphone=(), payment=()", Header(response, "Permissions-Policy"));
    }

    private static string Header(HttpResponseMessage response, string name) =>
        Assert.Single(response.Headers.GetValues(name));

    public void Dispose()
    {
        _app.Dispose();
        Directory.Delete(_webRoot, recursive: true);
    }

    private async Task<HttpResponseMessage> GetAsync(string path)
    {
        using var client = _app.CreateClient();
        return await client.GetAsync(path, TestContext.Current.CancellationToken);
    }
}
