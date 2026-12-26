using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Methi.Shared.Tests;

public class ServiceDefaultsExtensionsTests
{
    [Theory]
    [InlineData(HealthStatus.Healthy, HttpStatusCode.OK)]
    [InlineData(HealthStatus.Unhealthy, HttpStatusCode.ServiceUnavailable)]
    public async Task Health_reports_the_status_as_json(HealthStatus status, HttpStatusCode expectedCode)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = CreateApp(Environments.Production, status);
        await app.StartAsync(cancellationToken);

        using var response = await app.GetTestClient().GetAsync("/health", cancellationToken);

        Assert.Equal(expectedCode, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal($"{{\"status\":\"{status}\"}}", await response.Content.ReadAsStringAsync(cancellationToken));
    }

    [Theory]
    [InlineData("Development", HttpStatusCode.OK)]
    [InlineData("Production", HttpStatusCode.NotFound)]
    public async Task Api_docs_are_only_served_in_development(string environment, HttpStatusCode expectedCode)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = CreateApp(environment, HealthStatus.Healthy);
        await app.StartAsync(cancellationToken);

        using var response = await app.GetTestClient().GetAsync("/openapi/v1.json", cancellationToken);

        Assert.Equal(expectedCode, response.StatusCode);
    }

    [Theory]
    [InlineData("X-Content-Type-Options", "nosniff")]
    [InlineData("Cross-Origin-Resource-Policy", "same-origin")]
    public async Task Responses_carry_the_security_headers(string header, string value)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = CreateApp(Environments.Production, HealthStatus.Healthy);
        await app.StartAsync(cancellationToken);

        using var response = await app.GetTestClient().GetAsync("/health", cancellationToken);

        Assert.Equal(value, Assert.Single(response.Headers.GetValues(header)));
    }

    [Theory]
    [InlineData("/missing", HttpStatusCode.NotFound)]
    [InlineData("/boom", HttpStatusCode.InternalServerError)]
    public async Task Errors_are_problem_details_without_internal_details(string path, HttpStatusCode expectedCode)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = CreateApp(Environments.Development, HealthStatus.Healthy);
        app.MapGet("/boom", string () => throw new InvalidOperationException("secret detail"));
        await app.StartAsync(cancellationToken);

        using var response = await app.GetTestClient().GetAsync(path, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        Assert.Equal(expectedCode, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("\"traceId\"", body);
        Assert.DoesNotContain("secret detail", body);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Malformed_values_give_400(string environment)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = CreateApp(environment, HealthStatus.Healthy);
        app.MapGet("/number", (int value) => value);
        await app.StartAsync(cancellationToken);

        using var response = await app.GetTestClient().GetAsync("/number?value=abc", cancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_security_header_already_on_the_response_is_not_repeated()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = CreateApp(Environments.Production, HealthStatus.Healthy);
        app.MapGet("/proxied", (HttpResponse response) => response.Headers.Append("X-Content-Type-Options", "nosniff"));
        await app.StartAsync(cancellationToken);

        using var response = await app.GetTestClient().GetAsync("/proxied", cancellationToken);

        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }

    [Fact]
    public async Task Health_leaves_out_readiness_checks()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var app = CreateApp(Environments.Production, HealthStatus.Unhealthy, "ready");
        await app.StartAsync(cancellationToken);

        using var response = await app.GetTestClient().GetAsync("/health", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static WebApplication CreateApp(string environment, HealthStatus status, params string[] tags)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.AddServiceDefaults();
        builder.Services.AddHealthChecks().AddCheck("test", () => new HealthCheckResult(status), tags);
        var app = builder.Build();
        app.UseServiceDefaults();
        return app;
    }
}
