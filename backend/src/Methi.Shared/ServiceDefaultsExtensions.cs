using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Methi.Shared;

/// <summary>The setup every Methi service starts with: observability, API docs, errors and health.</summary>
public static class ServiceDefaultsExtensions
{
    /// <summary>Health checks with this tag report on <c>/health/ready</c> only.</summary>
    public const string ReadyTag = "ready";

    public static WebApplicationBuilder AddServiceDefaults(this WebApplicationBuilder builder)
    {
        builder.AddObservability();
        builder.Services.AddOpenApi();
        builder.Services.AddHealthChecks();
        builder.Services.AddProblemDetails();
        // Development would otherwise throw on a malformed value instead of answering 400.
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        return builder;
    }

    public static WebApplication UseServiceDefaults(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.Use(AddSecurityHeaders);
        // Metrics come before the error handlers, so that they count the status the visitor receives.
        app.UseObservability();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.MapStatus("/health", check => !check.Tags.Contains(ReadyTag));
        return app;
    }

    /// <summary>Reports whether the service can reach what it depends on, such as its database.</summary>
    public static WebApplication MapReadinessCheck(this WebApplication app)
    {
        app.MapStatus("/health/ready", check => check.Tags.Contains(ReadyTag));
        return app;
    }

    private static void MapStatus(this WebApplication app, string path, Func<HealthCheckRegistration, bool> checks) =>
        app.MapHealthChecks(path, new HealthCheckOptions { Predicate = checks, ResponseWriter = WriteStatusAsJson });

    // Set as the response starts, which replaces any copy already there, such as one a proxy passed on.
    private static Task AddSecurityHeaders(HttpContext context, RequestDelegate next)
    {
        context.Response.OnStarting(SetSecurityHeaders, context.Response);
        return next(context);
    }

    private static Task SetSecurityHeaders(object state)
    {
        var headers = ((HttpResponse)state).Headers;
        headers.XContentTypeOptions = "nosniff";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        return Task.CompletedTask;
    }

    private static Task WriteStatusAsJson(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsync($"{{\"status\":\"{report.Status}\"}}", context.RequestAborted);
    }
}
