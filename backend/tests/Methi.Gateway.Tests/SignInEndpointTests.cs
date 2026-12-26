using System.Net;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Methi.Gateway.Tests;

/// <summary>Where <c>/auth/login</c> and <c>/auth/register</c> send the browser.</summary>
public class SignInEndpointTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    [Theory]
    [InlineData("/auth/login", "login")]
    [InlineData("/auth/register", "create")]
    public async Task The_browser_is_sent_to_the_matching_Keycloak_page(string path, string prompt)
    {
        var address = await ChallengeAsync(path);

        Assert.StartsWith($"{GatewayFactory.Keycloak}/protocol/openid-connect/auth", address.AbsoluteUri);
        Assert.Equal(prompt, QueryHelpers.ParseQuery(address.Query)["prompt"]);
    }

    [Theory]
    [InlineData("/restaurants?page=2", "/restaurants?page=2")]
    [InlineData("//evil.example", "/")]
    [InlineData("https://evil.example/", "/")]
    public async Task Registering_keeps_only_a_return_address_inside_the_app(string returnUrl, string kept)
    {
        var address = await ChallengeAsync($"/auth/register?returnUrl={Uri.EscapeDataString(returnUrl)}");

        var options = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);
        var state = options.StateDataFormat.Unprotect(QueryHelpers.ParseQuery(address.Query)["state"]);
        Assert.Equal(kept, state!.RedirectUri);
    }

    private async Task<Uri> ChallengeAsync(string path)
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
        });

        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!;
    }
}
