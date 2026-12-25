using System.Diagnostics;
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

    public static Task SignedIn(HttpContext context, ClaimsPrincipal user) =>
        Record(context, user, SignIns, "signed in");

    public static Task SignedOut(HttpContext context) => Record(context, context.User, SignOuts, "signed out");

    private static Task Record(HttpContext context, ClaimsPrincipal user, Counter counter, string happened)
    {
        counter.Inc();
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Methy.SignIn");
        logger.LogInformation(
            "User {UserId} {Happened}, trace {TraceId}",
            user.FindFirstValue("sub"), happened, Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
        return Task.CompletedTask;
    }
}
