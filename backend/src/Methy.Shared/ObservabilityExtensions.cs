using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Prometheus;
using Serilog;
using Serilog.Extensions.Logging;
using Serilog.Formatting.Compact;
using Serilog.Sinks.OpenTelemetry;

namespace Methy.Shared;

/// <summary>Logging, tracing and metrics shared by every Methy service.</summary>
public static class ObservabilityExtensions
{
    private const string OtlpEndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";
    private const string OtlpLogsEndpointKey = "OTEL_EXPORTER_OTLP_LOGS_ENDPOINT";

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
        var configuration = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Service", serviceName)
            .WriteTo.Console(new RenderedCompactJsonFormatter());

        var logsEndpoint = builder.Configuration[OtlpLogsEndpointKey];
        if (!string.IsNullOrEmpty(logsEndpoint))
        {
            SendLogsTo(logsEndpoint, configuration, serviceName);
        }

        builder.Logging.ClearProviders();
        // AddSerilog() would override the configured log levels, so the provider is registered directly.
        // The factory makes the container dispose it, which sends the last logs on shutdown.
        builder.Services.AddSingleton<ILoggerProvider>(
            _ => new SerilogLoggerProvider(configuration.CreateLogger(), dispose: true));
    }

    private static void SendLogsTo(string endpoint, LoggerConfiguration configuration, string serviceName) =>
        configuration.WriteTo.OpenTelemetry(
            options =>
            {
                options.LogsEndpoint = endpoint;
                options.Protocol = OtlpProtocol.HttpProtobuf;
                options.ResourceAttributes = new Dictionary<string, object> { ["service.name"] = serviceName };
                // Without this, every batch of logs would create a trace of its own.
                options.OnBeginSuppressInstrumentation = SuppressInstrumentationScope.Begin;
            },
            ignoreEnvironment: true);

    private static void AddTracing(WebApplicationBuilder builder, string serviceName)
    {
        var exportTraces = !string.IsNullOrEmpty(builder.Configuration[OtlpEndpointKey]);

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing =>
            {
                tracing.AddAspNetCoreInstrumentation(options => options.Filter = ShouldTrace);
                tracing.AddHttpClientInstrumentation();
                // Messages continue the trace of the request that caused them (Methy.Messaging).
                tracing.AddSource("Methy.Messaging");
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
