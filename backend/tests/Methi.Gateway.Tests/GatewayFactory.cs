using System.Xml.Linq;
using Methi.Tests;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Methi.Gateway.Tests;

/// <summary>
/// The gateway over HTTPS, with sessions and cookie keys in memory and a made-up Keycloak, so no
/// services are needed.
/// </summary>
public class GatewayFactory : WebApplicationFactory<Program>
{
    public const string Keycloak = "https://localhost:8443/realms/methi";

    public GatewayFactory() => ClientOptions.BaseAddress = new Uri("https://localhost");

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDistributedCache>();
            services.AddDistributedMemoryCache();
            services.PostConfigure<KeyManagementOptions>(options => options.XmlRepository = new KeysInMemory());
            services.PostConfigure<OpenIdConnectOptions>(
                OpenIdConnectDefaults.AuthenticationScheme,
                options => options.ConfigurationManager =
                    new StaticConfigurationManager<OpenIdConnectConfiguration>(Metadata()));
        });

    private static OpenIdConnectConfiguration Metadata() => new()
    {
        Issuer = Keycloak,
        AuthorizationEndpoint = $"{Keycloak}/protocol/openid-connect/auth",
        TokenEndpoint = $"{Keycloak}/protocol/openid-connect/token",
        EndSessionEndpoint = $"{Keycloak}/protocol/openid-connect/logout",
        SigningKeys = { TestTokens.SigningKey },
    };

    private sealed class KeysInMemory : IXmlRepository
    {
        private readonly List<XElement> _elements = [];

        public IReadOnlyCollection<XElement> GetAllElements() => [.. _elements];

        public void StoreElement(XElement element, string friendlyName) => _elements.Add(element);
    }
}
