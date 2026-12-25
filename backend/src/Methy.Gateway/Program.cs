using System.Globalization;
using System.Threading.RateLimiting;
using Methy.Gateway.Hosting;
using Methy.Shared;
using Microsoft.AspNetCore.RateLimiting;

const string VisitorLimit = "visitor";

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var limit = builder.Configuration.GetRequiredSection("RateLimit");
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = SetRetryAfter;
    // One count per network address. Forwarded headers are not trusted yet (research.md, R6).
    options.AddPolicy(VisitorLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => limit.Get<FixedWindowRateLimiterOptions>()!));
});

var app = builder.Build();
app.UseHttpsOnly();
app.UseServiceDefaults();
app.UseAngularApp();
app.UseRateLimiter();
app.MapReverseProxy().RequireRateLimiting(VisitorLimit);
app.MapAngularApp();

await app.RunAsync();

static ValueTask SetRetryAfter(OnRejectedContext context, CancellationToken cancellationToken)
{
    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait))
    {
        context.HttpContext.Response.Headers.RetryAfter =
            Math.Ceiling(wait.TotalSeconds).ToString(CultureInfo.InvariantCulture);
    }

    return ValueTask.CompletedTask;
}
