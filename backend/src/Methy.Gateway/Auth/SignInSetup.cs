using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using StackExchange.Redis;

namespace Methy.Gateway.Auth;

/// <summary>
/// The gateway signs the browser in with Keycloak and keeps the tokens itself, as a backend for the
/// app (research.md, R1).
/// </summary>
public static class SignInSetup
{
    public static WebApplicationBuilder AddSignIn(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<SignInOptions>(builder.Configuration.GetSection(SignInOptions.Section));
        AddSessionStorage(builder);
        builder.Services.AddCsrfProtection();
        AddHandlers(builder.Services);
        return builder;
    }

    // Sessions and the keys that encrypt cookies live in Redis, so that they survive a restart and
    // every copy of the gateway sees them (FR-009).
    private static void AddSessionStorage(WebApplicationBuilder builder)
    {
        var address = builder.Configuration.GetConnectionString("Sessions");
        if (string.IsNullOrEmpty(address))
        {
            UseMemoryForSessions(builder);
            return;
        }

        var settings = ConfigurationOptions.Parse(address);
        // Keeps trying, rather than failing for good, when Redis is not there yet.
        settings.AbortOnConnectFail = false;
        var redis = new Lazy<IConnectionMultiplexer>(() => ConnectionMultiplexer.Connect(settings));
        builder.Services.AddStackExchangeRedisCache(
            cache => cache.ConnectionMultiplexerFactory = () => Task.FromResult(redis.Value));
        builder.Services.AddDataProtection()
            .SetApplicationName("Methy.Gateway")
            .PersistKeysToStackExchangeRedis(() => redis.Value.GetDatabase(), "methy:data-protection-keys");
    }

    // So that "dotnet run" works without Redis. Sessions then end when the gateway stops.
    private static void UseMemoryForSessions(WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException("ConnectionStrings:Sessions is not set.");
        }

        builder.Services.AddDistributedMemoryCache();
    }

    private static void AddHandlers(IServiceCollection services)
    {
        services.AddSingleton<SessionTicketStore>();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(ConfigureCookie)
            .AddOpenIdConnect();
        services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<SessionTicketStore, IOptions<SignInOptions>>((cookie, store, signIn) =>
            {
                cookie.SessionStore = store;
                cookie.ExpireTimeSpan = signIn.Value.Lifetime;
            });
        services.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
            .Configure<IOptions<SignInOptions>>((keycloak, signIn) => ConfigureKeycloak(keycloak, signIn.Value));
        services.AddAuthorization();
    }

    // The __Host- prefix makes the browser insist on Secure, Path=/ and no Domain. With no expiry
    // date, the cookie goes when the browser closes (FR-008a).
    private static void ConfigureCookie(CookieAuthenticationOptions cookie)
    {
        cookie.Cookie.Name = "__Host-methy-session";
        cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        cookie.Cookie.SameSite = SameSiteMode.Lax;
        cookie.Cookie.HttpOnly = true;
        cookie.SlidingExpiration = false;
        cookie.Events = new CookieAuthenticationEvents
        {
            // The API answers with a status. Only /auth/login sends a browser to Keycloak.
            OnRedirectToLogin = context => Refuse(context.Response, StatusCodes.Status401Unauthorized),
            OnRedirectToAccessDenied = context => Refuse(context.Response, StatusCodes.Status403Forbidden),
            OnSigningIn = context =>
            {
                context.Principal = SessionUser(context.Principal!);
                return Task.CompletedTask;
            },
            OnSigningOut = context => SignInEvents.SignedOut(context.HttpContext),
        };
    }

    private static Task Refuse(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;
        return Task.CompletedTask;
    }

    // A session keeps only the claims the app needs, not everything in the ID token.
    private static ClaimsPrincipal SessionUser(ClaimsPrincipal signedIn) => new(new ClaimsIdentity(
        signedIn.Claims.Where(claim => claim.Type is "sub" or "name" or "email" or "roles"),
        "Methy", "name", "roles"));

    private static void ConfigureKeycloak(OpenIdConnectOptions keycloak, SignInOptions signIn)
    {
        ConfigureClient(keycloak, signIn);
        // Authorisation code with PKCE, returned in the address of a GET.
        keycloak.ResponseType = OpenIdConnectResponseType.Code;
        keycloak.ResponseMode = OpenIdConnectResponseMode.Query;
        keycloak.UsePkce = true;
        keycloak.SaveTokens = true;
        keycloak.SignedOutRedirectUri = "/";
        // An ended Methy session is never restored silently by a Keycloak session that is still alive.
        keycloak.Events.OnRedirectToIdentityProvider = context =>
        {
            context.ProtocolMessage.Prompt = "login";
            return Task.CompletedTask;
        };
        keycloak.Events.OnTicketReceived = context => SignInEvents.SignedIn(context.HttpContext, context.Principal!);
    }

    private static void ConfigureClient(OpenIdConnectOptions keycloak, SignInOptions signIn)
    {
        keycloak.Authority = signIn.Authority;
        if (!string.IsNullOrEmpty(signIn.MetadataAddress))
        {
            keycloak.MetadataAddress = signIn.MetadataAddress;
        }

        // The settings may be fetched inside the local stack (FR-016).
        keycloak.RequireHttpsMetadata = false;
        keycloak.ClientId = signIn.ClientId;
        keycloak.ClientSecret = signIn.ClientSecret;
        keycloak.Scope.Clear();
        keycloak.Scope.Add("openid");
        keycloak.Scope.Add("profile");
        keycloak.Scope.Add("email");
        keycloak.MapInboundClaims = false;
        keycloak.TokenValidationParameters.NameClaimType = "name";
        keycloak.TokenValidationParameters.RoleClaimType = "roles";
    }
}
