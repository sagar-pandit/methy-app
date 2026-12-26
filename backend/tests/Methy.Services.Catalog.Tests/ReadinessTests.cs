using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Methy.Services.Catalog.Tests;

public class ReadinessTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    // Nothing listens on port 1, so every connection attempt fails.
    private const string UnreachableDatabase =
        "Server=127.0.0.1,1;Database=methy_catalog;User Id=nobody;Password=none;TrustServerCertificate=true";

    [Fact]
    public async Task Readiness_fails_quickly_when_the_database_is_unreachable()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = CreateClient();
        // The first request of a new service takes a while, which is not what is measured here.
        using var warmUp = await client.GetAsync("/health", cancellationToken);
        var watch = Stopwatch.StartNew();

        using var response = await client.GetAsync("/health/ready", cancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("{\"status\":\"Unhealthy\"}", await response.Content.ReadAsStringAsync(cancellationToken));
        // Retrying would take half a minute. The limit leaves room for a busy build machine.
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"Took {watch.Elapsed}");
    }

    [Fact]
    public async Task Health_does_not_depend_on_the_database()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private HttpClient CreateClient() =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Default", UnreachableDatabase);
            // No broker, so that this test never reaches a local stack that happens to be running.
            builder.UseSetting("RabbitMQ:Host", "");
        }).CreateClient();
}
