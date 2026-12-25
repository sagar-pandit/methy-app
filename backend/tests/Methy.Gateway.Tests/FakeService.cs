using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Methy.Gateway.Tests;

/// <summary>Stands in for a service on a free local port and remembers the last request.</summary>
public sealed class FakeService : IAsyncDisposable
{
    private readonly WebApplication _app;

    private FakeService(TimeSpan delay)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        _app = builder.Build();
        _app.Urls.Add("http://127.0.0.1:0");
        _app.Run(async context =>
        {
            LastPath = context.Request.Path + context.Request.QueryString;
            LastTraceParent = context.Request.Headers.TraceParent.ToString();
            LastHeaders = new HeaderDictionary(context.Request.Headers.ToDictionary());
            await Task.Delay(delay, context.RequestAborted);
            // Services add the same security headers as the gateway.
            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
            await context.Response.WriteAsJsonAsync(new { from = "a service" }, context.RequestAborted);
        });
    }

    public string Address => _app.Urls.Single();
    public string? LastPath { get; private set; }
    public string? LastTraceParent { get; private set; }
    public IHeaderDictionary? LastHeaders { get; private set; }

    public static async Task<FakeService> StartAsync(TimeSpan delay = default)
    {
        var service = new FakeService(delay);
        await service._app.StartAsync(TestContext.Current.CancellationToken);
        return service;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
