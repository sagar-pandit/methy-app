using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Antiforgery;

namespace Methy.Gateway.Auth;

/// <summary>
/// Refuses changes that another website triggers with a signed-in user's browser (research.md, R6).
/// The app reads one cookie and sends its value back, which no other site can do.
/// </summary>
public static class CsrfProtection
{
    private const string RequestTokenCookie = "XSRF-TOKEN";

    public static IServiceCollection AddCsrfProtection(this IServiceCollection services) =>
        services.AddAntiforgery(options =>
        {
            // The names Angular and the sign-out form use.
            options.HeaderName = "X-XSRF-TOKEN";
            options.FormFieldName = "__RequestVerificationToken";
            options.Cookie.Name = "__Host-methy-csrf";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });

    // Readable by scripts on purpose: the app reads this value and sends it back. It identifies
    // nobody, and the session cookie stays out of reach of scripts.
    [SuppressMessage("Security", "S3330", Justification = "The app's script has to read this cookie.")]
    public static void SendRequestToken(this IAntiforgery antiforgery, HttpContext context)
    {
        var token = antiforgery.GetAndStoreTokens(context).RequestToken!;
        var readable = new CookieOptions { HttpOnly = false, Secure = true, SameSite = SameSiteMode.Strict };
        context.Response.Cookies.Append(RequestTokenCookie, token, readable);
    }

    /// <summary>Checks every state-changing request that has a session. Reading is always allowed.</summary>
    public static WebApplication UseCsrfProtection(this WebApplication app)
    {
        var antiforgery = app.Services.GetRequiredService<IAntiforgery>();
        app.Use(async (context, next) =>
        {
            if (context.User.Identity?.IsAuthenticated == true && !await antiforgery.IsRequestValidAsync(context))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            await next(context);
        });
        return app;
    }
}
