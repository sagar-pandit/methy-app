using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Methy.Tests;

/// <summary>Signs access tokens as Keycloak would, with a key that only the tests hold.</summary>
public static class TestTokens
{
    public const string Issuer = "https://localhost:8443/realms/methy";
    public const string Audience = "methy-api";

    public static readonly SecurityKey SigningKey = new RsaSecurityKey(RSA.Create(2048)) { KeyId = "test" };

    /// <summary>The <c>sub</c> of the signed-in user, unless a test asks for someone else.</summary>
    public const string Subject = "0b6f7a1e-0000-4000-8000-000000000001";

    public static string Create(
        string issuer = Issuer,
        string audience = Audience,
        TimeSpan? expiresIn = null,
        SecurityKey? key = null,
        string subject = Subject,
        params string[] roles)
    {
        var expires = DateTime.UtcNow + (expiresIn ?? TimeSpan.FromMinutes(5));
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = expires.AddMinutes(-5),
            NotBefore = expires.AddMinutes(-5),
            Expires = expires,
            SigningCredentials = new SigningCredentials(key ?? SigningKey, SecurityAlgorithms.RsaSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", subject),
                new Claim("name", "Asha Rao"),
                new Claim("email", "customer@methy.local"),
            ]),
            Claims = new Dictionary<string, object> { ["roles"] = roles },
        });
    }

    /// <summary>Makes a service check tokens against the test key instead of fetching Keycloak's.</summary>
    public static void Trust(JwtBearerOptions options) =>
        options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(
            new OpenIdConnectConfiguration { Issuer = Issuer, SigningKeys = { SigningKey } });
}
