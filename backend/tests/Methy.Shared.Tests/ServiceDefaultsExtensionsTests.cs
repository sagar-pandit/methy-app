using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Methy.Shared.Tests;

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

    private static WebApplication CreateApp(string environment, HealthStatus status)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.AddServiceDefaults();
        builder.Services.AddHealthChecks().AddCheck("test", () => new HealthCheckResult(status));
        var app = builder.Build();
        app.UseServiceDefaults();
        return app;
    }
}
