using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;

namespace Methy.Shared.Tests;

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
}
