using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Methi.Gateway.Tests;

/// <summary>Renewing the 5-minute access token behind the user's back (research.md, R4).</summary>
public sealed class TokenRenewalTests(GatewayFactory factory) : IClassFixture<GatewayFactory>, IAsyncLifetime
{
    private const string Me = "/api/v1/me";

    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly FakeKeycloak _keycloak = new();
    private FakeService _service = null!;
    private WebApplicationFactory<Program> _app = null!;
    private HttpClient _browser = null!;
    private string _cookie = "";

    public async ValueTask InitializeAsync()
    {
        _service = await FakeService.StartAsync();
        _app = factory.With(_time, _keycloak).WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ReverseProxy:Clusters:ordering:Destinations:primary:Address", _service.Address);
            builder.UseSetting("ReverseProxy:Clusters:catalog:Destinations:primary:Address", _service.Address);
        });
        _browser = _app.CreateBrowser();
        _cookie = TestSession.Pair(await _app.SignInAsync("customer"));
    }

    public async ValueTask DisposeAsync()
    {
        _browser.Dispose();
        await _app.DisposeAsync();
        await _service.DisposeAsync();
    }

    [Fact]
    public async Task A_token_with_more_than_30_seconds_left_is_not_renewed()
    {
        _time.Advance(TimeSpan.FromMinutes(4));

        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Me));
        Assert.Empty(_keycloak.Requests);
    }

    [Fact]
    public async Task A_token_about_to_expire_is_renewed_with_the_claims_of_the_new_one()
    {
        _keycloak.Roles = ["driver"];
        _time.Advance(TimeSpan.FromSeconds(280));

        using var session = await _browser.SendAsync(HttpMethod.Get, "/api/v1/session", _cookie);

        Assert.Contains("\"roles\":[\"driver\"]", await ReadAsync(session));
        var asked = Assert.Single(_keycloak.Requests);
        Assert.Equal("refresh_token", asked["grant_type"]);
        Assert.Equal(TestSession.RefreshToken, asked["refresh_token"]);
        Assert.Equal("methi-gateway", asked["client_id"]);
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Me));
        Assert.Equal($"Bearer {FakeKeycloak.AccessToken}", _service.LastHeaders!.Authorization.ToString());
        Assert.Single(_keycloak.Requests);
    }

    [Fact]
    public async Task A_refused_renewal_ends_the_session()
    {
        _keycloak.Refuses = true;
        _time.Advance(TimeSpan.FromSeconds(280));

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(Me));
        Assert.False(await _browser.IsSignedInAsync(_cookie));
        Assert.Single(_keycloak.Requests);
    }

    [Fact]
    public async Task While_Keycloak_is_unreachable_the_session_stays_and_only_protected_requests_fail()
    {
        _keycloak.IsUnreachable = true;
        _time.Advance(TimeSpan.FromSeconds(280));

        using var refused = await _browser.SendAsync(HttpMethod.Get, Me, _cookie);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
        Assert.Null(_service.LastHeaders);
        Assert.True(await _browser.IsSignedInAsync(_cookie));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync("/api/v1/restaurants"));

        _keycloak.IsUnreachable = false;
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Me));
    }

    private async Task<HttpStatusCode> StatusOfAsync(string path)
    {
        using var response = await _browser.SendAsync(HttpMethod.Get, path, _cookie);
        return response.StatusCode;
    }

    private static Task<string> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
}
