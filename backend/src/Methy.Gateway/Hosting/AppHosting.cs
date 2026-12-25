namespace Methy.Gateway.Hosting;

/// <summary>Serves the Angular app from the same address as the API (research.md, R12).</summary>
public static class AppHosting
{
    private const string Page = "index.html";

    public static WebApplication UseAngularApp(this WebApplication app)
    {
        app.UseStaticFiles(Files(app.Configuration));
        return app;
    }

    /// <summary>Paths of the app's own pages get its page. Unknown API paths stay not found.</summary>
    public static WebApplication MapAngularApp(this WebApplication app)
    {
        app.Map("/api/{**path}", NotFound);
        app.Map("/auth/{**path}", NotFound);
        app.MapFallbackToFile(Page, Files(app.Configuration));
        return app;
    }

    private static IResult NotFound() => Results.Problem(statusCode: StatusCodes.Status404NotFound);

    private static StaticFileOptions Files(IConfiguration configuration)
    {
        var policy = ContentSecurityPolicy(configuration);
        return new StaticFileOptions
        {
            OnPrepareResponse = file =>
            {
                if (file.File.Name != Page)
                {
                    return;
                }

                SetPageHeaders(file.Context.Response.Headers, policy);
            },
        };
    }

    private static void SetPageHeaders(IHeaderDictionary headers, string contentSecurityPolicy)
    {
        headers.ContentSecurityPolicy = contentSecurityPolicy;
        // No other site's window or content shares the page's process.
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Cross-Origin-Embedder-Policy"] = "require-corp";
        headers["Permissions-Policy"] = "camera=(), geolocation=(), microphone=(), payment=()";
        // The page names the current build's files, so it is checked again each time.
        headers.CacheControl = "no-cache";
    }

    // Angular adds component styles as they are needed, hence 'unsafe-inline' for styles only.
    // Signing out posts a form that is redirected to Keycloak, so form-action names its address.
    private static string ContentSecurityPolicy(IConfiguration configuration)
    {
        var keycloak = new Uri(configuration.GetRequiredSection("SignIn:Authority").Value!);
        return "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; "
            + "img-src 'self' data:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'; "
            + $"form-action 'self' {keycloak.GetLeftPart(UriPartial.Authority)}";
    }
}
