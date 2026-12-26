using System.Diagnostics;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Methi.Shared;

/// <summary>
/// How a service learns who is calling: it checks the access token itself (research.md, R8 and R9).
/// </summary>
public static class AuthenticationExtensions
{
    // Clocks differ a little. The default of 5 minutes would double how long a removed role keeps working.
    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    public static WebApplicationBuilder AddMethiAuthentication(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("Jwt");
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options => Configure(options, settings));
        builder.Services.AddAuthorization();
        return builder;
    }

    private static void Configure(JwtBearerOptions options, IConfiguration settings)
    {
        // The issuer is Keycloak's public address. Its keys may be fetched inside the local stack.
        options.MetadataAddress = settings["MetadataAddress"]!;
        options.RequireHttpsMetadata = false;
        // Claims keep the names they have in the token: sub, name, email and roles.
        options.MapInboundClaims = false;
        options.TokenValidationParameters.ValidIssuer = settings["Issuer"];
        options.TokenValidationParameters.ValidAudience = settings["Audience"];
        options.TokenValidationParameters.ClockSkew = ClockSkew;
        options.TokenValidationParameters.NameClaimType = "name";
        options.TokenValidationParameters.RoleClaimType = "roles";
        options.Events = new JwtBearerEvents
        {
            OnChallenge = context => LogRefusal(
                context.HttpContext, StatusCodes.Status401Unauthorized,
                context.AuthenticateFailure?.GetType().Name ?? "no token"),
            OnForbidden = context => LogRefusal(context.HttpContext, StatusCodes.Status403Forbidden, "missing role"),
        };
    }

    // The token is never logged, and nor is anything taken from it.
    private static Task LogRefusal(HttpContext context, int statusCode, string reason)
    {
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Methi.Authentication");
        logger.LogWarning(
            "Refused {Path} with {StatusCode}, trace {TraceId}: {Reason}",
            // The caller chose the path, so no part of it may start a new line in the log.
            context.Request.Path.ToUriComponent().ReplaceLineEndings(string.Empty), statusCode, Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier, reason);
        return Task.CompletedTask;
    }
}
