namespace Methy.Gateway.Auth;

/// <summary>The <c>SignIn</c> settings.</summary>
public sealed class SignInOptions
{
    public const string Section = "SignIn";

    /// <summary>Keycloak's public address of the realm, which is also the issuer of its tokens.</summary>
    public string Authority { get; set; } = "";

    /// <summary>Where the gateway reads Keycloak's settings, if that is an internal address.</summary>
    public string MetadataAddress { get; set; } = "";

    public string ClientId { get; set; } = "methy-gateway";
    public string ClientSecret { get; set; } = "";

    /// <summary>A session ends after this long without a request.</summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>A session ends this long after signing in, however active.</summary>
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(10);
}
