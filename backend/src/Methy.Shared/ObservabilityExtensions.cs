using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Prometheus;
using Serilog;
using Serilog.Formatting.Compact;

namespace Methy.Shared;

/// <summary>Logging, tracing and metrics shared by every Methy service.</summary>
public static class ObservabilityExtensions
{
    private const string OtlpEndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";

    public static WebApplicationBuilder AddObservability(this WebApplicationBuilder builder)
    {
        var serviceName = builder.Environment.ApplicationName;
        AddStructuredLogging(builder, serviceName);
        AddTracing(builder, serviceName);
        return builder;
    }

    public static WebApplication UseObservability(this WebApplication app)
    {
        app.UseHttpMetrics();
        app.MapMetrics();
        return app;
    }

    // Serilog is a provider behind ILogger, so the "Logging" section still controls log levels.
    private static void AddStructuredLogging(WebApplicationBuilder builder, string serviceName)
    {
        var logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Service", serviceName)
            .WriteTo.Console(new RenderedCompactJsonFormatter())
            .CreateLogger();

        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(logger, dispose: true);
    }

    private static void AddTracing(WebApplicationBuilder builder, string serviceName)
    {
        var exportTraces = !string.IsNullOrEmpty(builder.Configuration[OtlpEndpointKey]);

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing =>
            {
                tracing.AddAspNetCoreInstrumentation(options => options.Filter = ShouldTrace);
                tracing.AddHttpClientInstrumentation();
                if (exportTraces)
                {
                    tracing.AddOtlpExporter();
                }
            });
    }

    // Probes and scrapes run every few seconds and would drown out real requests.
    private static bool ShouldTrace(HttpContext context) =>
        !context.Request.Path.StartsWithSegments("/health")
        && !context.Request.Path.StartsWithSegments("/metrics");
}
