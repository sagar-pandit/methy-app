using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;

namespace Methi.Shared.Tests;

public class ObservabilityExtensionsTests
{
    [Theory]
    [InlineData("/work", true)]
    [InlineData("/health", false)]
    [InlineData("/metrics", false)]
    public async Task Only_real_requests_are_traced(string path, bool traced)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.AddObservability();
        await using var app = builder.Build();
        app.UseObservability();
        bool? recorded = null;
        app.Use((context, next) =>
        {
            recorded = Activity.Current?.Recorded;
            return next(context);
        });
        app.MapGet("/work", () => "ok");
        app.MapGet("/health", () => "ok");
        await app.StartAsync(cancellationToken);

        using var response = await app.GetTestClient().GetAsync(path, cancellationToken);

        response.EnsureSuccessStatusCode();
        Assert.Equal(traced, recorded);
    }

    [Fact]
    public async Task The_logging_section_controls_the_log_level()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["Logging:LogLevel:Default"] = "Warning";
        builder.AddObservability();
        await using var app = builder.Build();

        Assert.True(app.Logger.IsEnabled(LogLevel.Warning));
        Assert.False(app.Logger.IsEnabled(LogLevel.Information));
    }

    [Fact]
    public async Task Logs_are_sent_to_the_logs_endpoint()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var collector = WebApplication.CreateSlimBuilder().Build();
        collector.Urls.Add("http://127.0.0.1:0");
        collector.MapPost("/logs", async (HttpRequest request) =>
        {
            using var reader = new StreamReader(request.Body);
            received.TrySetResult(await reader.ReadToEndAsync(cancellationToken));
        });
        await collector.StartAsync(cancellationToken);
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["OTEL_EXPORTER_OTLP_LOGS_ENDPOINT"] = $"{collector.Urls.Single()}/logs";
        builder.AddObservability();
        await using var app = builder.Build();

        app.Logger.LogWarning("Order {OrderId} is late", 42);

        var body = await received.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
        Assert.Contains("Order 42 is late", body);
    }
}
