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

    private static readonly Counter SessionsEnded = Metrics.CreateCounter(
        "methy_sessions_ended_total", "Sessions ended other than by signing out.", "reason");

    private static readonly Counter RenewalFailures = Metrics.CreateCounter(
        "methy_token_renewal_failures_total", "Token renewals that got no usable answer from Keycloak.");

    public static void SessionEnded(HttpContext context, string? userId, string reason)
    {
        SessionsEnded.WithLabels(reason).Inc();
        Logger(context).LogInformation(
            "Session of user {UserId} ended: {Reason}, trace {TraceId}", userId, reason, TraceId(context));
    }

    public static void RenewalFailed(HttpContext context, string? userId)
    {
        RenewalFailures.Inc();
        Logger(context).LogWarning(
            "Tokens of user {UserId} could not be renewed, trace {TraceId}", userId, TraceId(context));
    }

    public static void SessionsUnreachable(HttpContext context, Exception exception) =>
        Logger(context).LogError(exception, "Sessions cannot be reached, trace {TraceId}", TraceId(context));

    // The failure's message describes the step that failed, and carries no token or code.
    public static void SignInFailed(HttpContext context, Exception? failure) =>
        Logger(context).LogWarning(
            "A sign-in failed: {Reason}, trace {TraceId}", failure?.Message, TraceId(context));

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
