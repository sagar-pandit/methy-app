using System.Net;
using Methi.Tests;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Methi.Gateway.Tests;

public class CsrfTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    private const string Session = "/api/v1/session";
    private const string Logout = "/auth/logout";
    private const string TokenField = "__RequestVerificationToken";

    [Fact]
    public async Task A_visitor_is_told_that_nobody_is_signed_in()
    {
        using var browser = factory.CreateBrowser();

        using var response = await browser.SendAsync(HttpMethod.Get, Session);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"isSignedIn":false}""", await ReadAsync(response));
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task A_signed_in_user_is_named_and_given_the_tokens_against_forged_requests()
    {
        using var browser = factory.CreateBrowser();
        var session = TestSession.Pair(await factory.SignInAsync("customer"));

        using var response = await browser.SendAsync(HttpMethod.Get, Session, session);

        Assert.Equal("""{"isSignedIn":true,"name":"Asha Rao","roles":["customer"]}""", await ReadAsync(response));
        var cookies = response.Headers.GetValues("Set-Cookie").Select(cookie => cookie.ToLowerInvariant()).ToArray();
        var readable = Assert.Single(cookies, cookie => cookie.StartsWith("xsrf-token="));
        Assert.Contains("; secure", readable);
        Assert.Contains("; samesite=strict", readable);
        Assert.DoesNotContain("httponly", readable);
        var secret = Assert.Single(cookies, cookie => cookie.StartsWith("__host-methi-csrf="));
        Assert.Contains("; secure", secret);
        Assert.Contains("; samesite=strict", secret);
        Assert.Contains("; httponly", secret);
        Assert.Contains("; path=/", secret);
    }

    [Theory]
    [InlineData(Logout, null)]
    [InlineData(Logout, "made-up")]
    [InlineData("/api/v1/restaurants", null)]
    public async Task A_change_without_the_right_token_is_refused_and_does_nothing(string path, string? token)
    {
        using var browser = factory.CreateBrowser();
        var (cookies, _) = await SignInAndReadTokenAsync(browser);
        (string, string)[] headers = token is null ? [] : [("X-XSRF-TOKEN", token)];

        using var response = await browser.SendAsync(HttpMethod.Post, path, cookies, headers);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var after = await browser.SendAsync(HttpMethod.Get, Session, cookies);
        Assert.Contains("\"isSignedIn\":true", await ReadAsync(after));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Signing_out_with_the_token_ends_the_session_here_and_at_Keycloak(bool asHeader)
    {
        using var browser = factory.CreateBrowser();
        var (cookies, token) = await SignInAndReadTokenAsync(browser);
        using var request = new HttpRequestMessage(HttpMethod.Post, Logout);
        request.Headers.Add("Cookie", cookies);
        if (asHeader)
        {
            request.Headers.Add("X-XSRF-TOKEN", token);
        }
        else
        {
            request.Content = new FormUrlEncodedContent([new KeyValuePair<string, string>(TokenField, token)]);
        }

        using var response = await browser.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith($"{GatewayFactory.Keycloak}/protocol/openid-connect/logout?", response.Headers.Location!.OriginalString);
        Assert.Contains($"id_token_hint={TestSession.IdToken}", response.Headers.Location.OriginalString);
        using var after = await browser.SendAsync(HttpMethod.Get, Session, cookies);
        Assert.Equal("""{"isSignedIn":false}""", await ReadAsync(after));
    }

    [Fact]
    public async Task Signing_out_without_a_session_goes_straight_to_the_app()
    {
        using var browser = factory.CreateBrowser();

        using var response = await browser.SendAsync(HttpMethod.Post, Logout);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task A_refused_request_is_recorded_with_the_user_and_the_trace()
    {
        var logs = new RecordedLogs();
        await using var gateway = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(logs)));
        using var browser = gateway.CreateBrowser();
        var session = TestSession.Pair(await gateway.SignInAsync("customer"));

        using var unknown = await browser.SendAsync(HttpMethod.Get, "/api/v1/me");
        using var forged = await browser.SendAsync(HttpMethod.Post, Logout, session);

        var refusals = logs.Entries
            .Where(entry => entry.Category == "Methi.SignIn" && entry.Text.Contains("refused"))
            .ToArray();
        Assert.Equal([401, 403], refusals.Select(entry => entry.Values["StatusCode"]));
        Assert.Equal(
            [null, "0b6f7a1e-0000-4000-8000-000000000001"], refusals.Select(entry => entry.Values["UserId"]));
        Assert.All(refusals, entry => Assert.NotEmpty(Assert.IsType<string>(entry.Values["TraceId"])));
    }

    private async Task<(string Cookies, string Token)> SignInAndReadTokenAsync(HttpClient browser)
    {
        var session = TestSession.Pair(await factory.SignInAsync("customer"));
        using var response = await browser.SendAsync(HttpMethod.Get, Session, session);
        var set = response.Headers.GetValues("Set-Cookie").Select(TestSession.Pair).ToArray();
        var token = set.Single(cookie => cookie.StartsWith("XSRF-TOKEN=")).Split('=', 2)[1];
        return (string.Join("; ", set.Prepend(session)), token);
    }

    private static Task<string> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
}
