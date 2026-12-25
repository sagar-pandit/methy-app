using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Methy.Tests;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Methy.Gateway.Tests;

/// <summary>Answers as Keycloak's token endpoint would, and remembers what it was asked.</summary>
public sealed class FakeKeycloak : HttpMessageHandler
{
    public const string AccessToken = "renewed-access-token";

    private readonly List<Dictionary<string, string>> _requests = [];

    public IReadOnlyList<Dictionary<string, string>> Requests => _requests;

    public string[] Roles { get; set; } = ["customer"];

    /// <summary>The value that ties an ID token to the sign-in that asked for it.</summary>
    public string? Nonce { get; set; }

    /// <summary>Keycloak no longer accepts the refresh token.</summary>
    public bool Refuses { get; set; }

    public bool IsUnreachable { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken));
        _requests.Add(form.ToDictionary(field => field.Key, field => field.Value.ToString()));
        if (IsUnreachable)
        {
            throw new HttpRequestException("Connection refused.");
        }

        return Refuses
            ? Answer(HttpStatusCode.BadRequest, new { error = "invalid_grant" })
            : Answer(HttpStatusCode.OK, new
            {
                access_token = AccessToken,
                refresh_token = "renewed-refresh-token",
                id_token = CreateIdToken(),
                token_type = "Bearer",
                expires_in = 300,
            });
    }

    private static HttpResponseMessage Answer(HttpStatusCode status, object body) =>
        new(status) { Content = JsonContent.Create(body) };

    private string CreateIdToken()
    {
        var claims = new Dictionary<string, object> { ["roles"] = Roles };
        if (Nonce is not null)
        {
            claims["nonce"] = Nonce;
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = GatewayFactory.Keycloak,
            Audience = "methy-gateway",
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(TestTokens.SigningKey, SecurityAlgorithms.RsaSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", "0b6f7a1e-0000-4000-8000-000000000001"),
                new Claim("name", "Asha Rao"),
                new Claim("email", "customer@methy.local"),
            ]),
            Claims = claims,
        });
    }
}
