using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using StackExchange.Redis;

namespace Methi.Gateway.Auth;

/// <summary>
/// What happens when sessions or Keycloak cannot be reached, or a sign-in fails. Protected requests
/// are answered with 503, browsers are shown a page about it, and public requests carry on.
/// </summary>
public static class SignInUnavailable
{
    public const string ProblemPage = "/sign-in-problem";
    private const string RetryCookie = "__Host-methi-retry";
    private static readonly object SessionsUnreadable = new();
    private static readonly object TokensNotRenewed = new();

    public static bool IsConnectionProblem(Exception exception) => exception is RedisException or TimeoutException;

    public static void SessionsCannotBeRead(HttpContext context) => context.Items[SessionsUnreadable] = true;

    public static void TokensCannotBeRenewed(HttpContext context) => context.Items[TokensNotRenewed] = true;

    /// <summary>Catches sessions that cannot be saved. It goes before authentication.</summary>
    public static WebApplication UseSessionFailureHandling(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception exception) when (IsConnectionProblem(exception) && !context.Response.HasStarted)
            {
                SignInEvents.SessionsUnreachable(context, exception);
                context.Response.Clear();
                Answer(context, isNavigation: !context.Request.Path.StartsWithSegments("/api"));
            }
        });
        return app;
    }

    /// <summary>Refuses what cannot be served. It goes after authentication.</summary>
    public static WebApplication UseSignInUnavailable(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            var isProtected = context.GetEndpoint()?.Metadata.GetMetadata<IAuthorizeData>() is not null;
            var unreadable = context.Items.ContainsKey(SessionsUnreadable);
            if (unreadable && path == "/auth/logout")
            {
                Answer(context, isNavigation: true);
            }
            else if ((unreadable && (isProtected || path == "/api/v1/session"))
                || (isProtected && context.Items.ContainsKey(TokensNotRenewed)))
            {
                Answer(context, isNavigation: false);
            }
            else
            {
                await next(context);
            }
        });
        return app;
    }

    /// <summary>An expired attempt starts again once. Anything else shows the problem page.</summary>
    public static Task HandleFailedSignIn(RemoteFailureContext context)
    {
        var expired = context.Failure?.Message == "Correlation failed."
            || context.Request.Query["error_description"] == "authentication_expired";
        if (expired && !context.Request.Cookies.ContainsKey(RetryCookie))
        {
            context.Response.Cookies.Append(RetryCookie, "1", RetryOptions(TimeSpan.FromMinutes(5)));
            var returnUrl = ReturnUrl.InApp(context.Properties?.RedirectUri);
            context.Response.Redirect($"/auth/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
        }
        else
        {
            SignInEvents.SignInFailed(context.HttpContext, context.Failure);
            context.Response.Redirect(ProblemPage);
        }

        context.HandleResponse();
        return Task.CompletedTask;
    }

    /// <summary>A sign-in that worked may be restarted again another time.</summary>
    public static void ForgetRetry(HttpContext context) =>
        context.Response.Cookies.Delete(RetryCookie, RetryOptions(maxAge: null));

    private static CookieOptions RetryOptions(TimeSpan? maxAge) =>
        new() { Secure = true, HttpOnly = true, SameSite = SameSiteMode.Lax, MaxAge = maxAge };

    private static void Answer(HttpContext context, bool isNavigation)
    {
        if (isNavigation)
        {
            context.Response.Redirect(ProblemPage);
        }
        else
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        }
    }
}
