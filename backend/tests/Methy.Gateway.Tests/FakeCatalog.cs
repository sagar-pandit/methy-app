using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Methy.Gateway.Tests;

/// <summary>Stands in for Catalog on a free local port and remembers the last request.</summary>
public sealed class FakeCatalog : IAsyncDisposable
{
    private readonly WebApplication _app;

    private FakeCatalog(TimeSpan delay)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        _app = builder.Build();
        _app.Urls.Add("http://127.0.0.1:0");
        _app.Run(async context =>
        {
            LastPath = context.Request.Path + context.Request.QueryString;
            LastTraceParent = context.Request.Headers.TraceParent.ToString();
            await Task.Delay(delay, context.RequestAborted);
            // Catalog adds the same security headers as the gateway.
            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
            await context.Response.WriteAsJsonAsync(new { from = "catalog" }, context.RequestAborted);
        });
    }

    public string Address => _app.Urls.Single();
    public string? LastPath { get; private set; }
    public string? LastTraceParent { get; private set; }

    public static async Task<FakeCatalog> StartAsync(TimeSpan delay = default)
    {
        var catalog = new FakeCatalog(delay);
        await catalog._app.StartAsync(TestContext.Current.CancellationToken);
        return catalog;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
