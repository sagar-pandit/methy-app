using Microsoft.AspNetCore.Http.Extensions;

namespace Methi.Gateway.Hosting;

/// <summary>
/// Keeps users on HTTPS (research.md, R11). Only health probes and metric scrapes, which stay inside
/// the network, may use plain HTTP.
/// </summary>
public static class HttpsOnly
{
    public static WebApplication UseHttpsOnly(this WebApplication app)
    {
        var redirectPort = app.Configuration.GetValue<int>("Https:RedirectPort");
        var internalPort = app.Configuration.GetValue<int>("Https:InternalPort");

        // Sent over HTTPS only, and never for localhost.
        app.UseHsts();
        app.Use((context, next) =>
        {
            if (context.Request.IsHttps || IsInternalCall(context, internalPort))
            {
                return next(context);
            }

            RedirectToHttps(context, redirectPort);
            return Task.CompletedTask;
        });
        return app;
    }

    private static bool IsInternalCall(HttpContext context, int internalPort) =>
        context.Connection.LocalPort == internalPort
        && (context.Request.Path == "/health" || context.Request.Path == "/metrics");

    // 308 keeps the method, so a form posted by mistake over HTTP is not turned into a GET.
    private static void RedirectToHttps(HttpContext context, int port)
    {
        var request = context.Request;
        var address = UriHelper.BuildAbsolute(
            Uri.UriSchemeHttps, new HostString(request.Host.Host, port),
            request.PathBase, request.Path, request.QueryString);
        context.Response.Redirect(address, permanent: true, preserveMethod: true);
    }
}
