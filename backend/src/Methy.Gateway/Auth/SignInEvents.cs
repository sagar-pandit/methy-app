using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using Prometheus;

namespace Methy.Gateway.Auth;

/// <summary>
/// Records and counts what happens to sessions (research.md, R14). Never a password, token or
/// session key. Failed passwords are recorded by Keycloak, which is the only one to see them.
/// </summary>
public static class SignInEvents
{
    private static readonly Counter SignIns = Metrics.CreateCounter("methy_sign_ins_total", "Completed sign-ins.");
    private static readonly Counter SignOuts = Metrics.CreateCounter("methy_sign_outs_total", "Sign-outs.");

    private static readonly Counter Refusals = Metrics.CreateCounter(
        "methy_refused_requests_total", "Requests refused with 401 or 403.", "status");

    /// <summary>Records every request answered with 401 or 403, whichever step refused it.</summary>
    public static WebApplication UseRefusalRecording(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            await next(context);
            if (context.Response.StatusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden)
            {
                Refused(context);
            }
        });
        return app;
    }

    public static Task SignedIn(HttpContext context, ClaimsPrincipal user) =>
        Record(context, user, SignIns, "signed in");

    public static Task SignedOut(HttpContext context) => Record(context, context.User, SignOuts, "signed out");

    private static void Refused(HttpContext context)
    {
        var status = context.Response.StatusCode;
        Refusals.WithLabels(status.ToString(CultureInfo.InvariantCulture)).Inc();
        Logger(context).LogWarning(
            "Request refused with {StatusCode} for user {UserId}, trace {TraceId}",
            status, context.User.FindFirstValue("sub"), TraceId(context));
    }

    private static Task Record(HttpContext context, ClaimsPrincipal user, Counter counter, string happened)
    {
        counter.Inc();
        Logger(context).LogInformation(
            "User {UserId} {Happened}, trace {TraceId}",
            user.FindFirstValue("sub"), happened, TraceId(context));
        return Task.CompletedTask;
    }

    private static ILogger Logger(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Methy.SignIn");

    private static string TraceId(HttpContext context) =>
        Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
}
