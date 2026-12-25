using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.Keycloak;
using Testcontainers.Redis;

[assembly: AssemblyFixture(typeof(Methy.Gateway.IntegrationTests.SignInStackFixture))]

namespace Methy.Gateway.IntegrationTests;

/// <summary>Keycloak with the committed realm file and Redis, both in containers of their own.</summary>
public sealed class SignInStackFixture : IAsyncLifetime
{
    public const string SamplePassword = "Integration-Password-1";
    private const string ClientSecret = "integration-client-secret";

    /// <summary>The address the realm allows Keycloak to send the browser back to.</summary>
    public static readonly Uri GatewayAddress = new("https://localhost:5001");

    private readonly KeycloakContainer _keycloak = new KeycloakBuilder("quay.io/keycloak/keycloak:26.8.4")
        .WithRealm(Path.Combine(AppContext.BaseDirectory, "methy-realm.json"))
        .WithEnvironment("GATEWAY_CLIENT_SECRET", ClientSecret)
        .WithEnvironment("SAMPLE_USER_PASSWORD", SamplePassword)
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:8.6").Build();

    public Uri Authority => new(new Uri(_keycloak.GetBaseAddress()), "realms/methy");

    public KeycloakAdmin Admin => new(new Uri(_keycloak.GetBaseAddress()));

    /// <summary>A gateway of its own, sharing Keycloak and the sessions with any other.</summary>
    public WebApplicationFactory<Program> CreateGateway(Action<IWebHostBuilder>? configure = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("SignIn:Authority", Authority.AbsoluteUri);
            builder.UseSetting("SignIn:MetadataAddress", $"{Authority.AbsoluteUri}/.well-known/openid-configuration");
            builder.UseSetting("SignIn:ClientSecret", ClientSecret);
            builder.UseSetting("ConnectionStrings:Sessions", _redis.GetConnectionString());
            configure?.Invoke(builder);
        });

    public async ValueTask InitializeAsync() => await Task.WhenAll(_keycloak.StartAsync(), _redis.StartAsync());

    public async ValueTask DisposeAsync()
    {
        await _keycloak.DisposeAsync();
        await _redis.DisposeAsync();
    }
}
