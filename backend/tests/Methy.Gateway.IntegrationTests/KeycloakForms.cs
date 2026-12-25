using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Methy.Gateway.IntegrationTests;

/// <summary>A page of Keycloak's: its text, and where its form is sent.</summary>
public sealed record KeycloakPage(string Html)
{
    public Uri FormAction => new(WebUtility.HtmlDecode(
        Regex.Match(Html, "<form[^>]*\\saction=\"([^\"]+)\"").Groups[1].Value));

    public bool AsksForThePassword => Html.Contains("type=\"password\"");
}

/// <summary>
/// A browser going between the gateway and Keycloak: it follows the redirects by hand, fills in
/// Keycloak's forms and keeps each side's cookies.
/// </summary>
public sealed class KeycloakForms : IDisposable
{
    private readonly HttpClient _keycloak = new(new CookieHandler());

    public KeycloakForms(WebApplicationFactory<Program> gateway) =>
        Gateway = gateway.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = SignInStackFixture.GatewayAddress,
            AllowAutoRedirect = false,
        });

    public HttpClient Gateway { get; }

    /// <summary>Opens a page, following any redirects that stay within Keycloak.</summary>
    public async Task<KeycloakPage> OpenAsync(Uri address)
    {
        var response = await _keycloak.GetAsync(address, TestContext.Current.CancellationToken);
        while (response.Headers.Location is { } next)
        {
            Assert.Equal(address.Authority, next.Authority);
            response.Dispose();
            response = await _keycloak.GetAsync(next, TestContext.Current.CancellationToken);
        }

        using (response)
        {
            return new KeycloakPage(await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync());
        }
    }

    /// <summary>Follows an address that should answer with a redirect, and returns where it leads.</summary>
    public async Task<Uri> FollowAsync(Uri address)
    {
        using var response = await _keycloak.GetAsync(address, TestContext.Current.CancellationToken);
        return response.Headers.Location ?? throw new InvalidOperationException(
            $"{address.AbsolutePath} answered {(int)response.StatusCode} without a redirect.");
    }

    /// <summary>Asks the gateway to sign in, and opens the Keycloak page it sends the browser to.</summary>
    public Task<KeycloakPage> StartSignInAsync(string returnUrl = "/") => StartAsync("/auth/login", returnUrl);

    /// <summary>Asks the gateway for a new account, and opens Keycloak's registration page.</summary>
    public Task<KeycloakPage> StartRegistrationAsync(string returnUrl = "/") =>
        StartAsync("/auth/register", returnUrl);

    public Task<HttpResponseMessage> PostRegistrationAsync(KeycloakPage page, string email, string password) =>
        PostAsync(
            page,
            ("email", email),
            ("password", password),
            ("password-confirm", password),
            ("firstName", "New"),
            ("lastName", "Visitor"));

    private async Task<KeycloakPage> StartAsync(string endpoint, string returnUrl)
    {
        using var challenge = await Gateway.GetAsync(
            $"{endpoint}?returnUrl={Uri.EscapeDataString(returnUrl)}", TestContext.Current.CancellationToken);
        return await OpenAsync(challenge.Headers.Location!);
    }

    public Task<HttpResponseMessage> PostAsync(KeycloakPage page, params (string Name, string Value)[] fields)
    {
        var form = new FormUrlEncodedContent(fields.ToDictionary(field => field.Name, field => field.Value));
        return _keycloak.PostAsync(page.FormAction, form, TestContext.Current.CancellationToken);
    }

    public Task<HttpResponseMessage> PostSignInAsync(KeycloakPage page, string email, string password) =>
        PostAsync(page, ("username", email), ("password", password), ("credentialId", ""));

    /// <summary>Signs in all the way, and returns the gateway's answer to Keycloak's redirect.</summary>
    public async Task<HttpResponseMessage> SignInAsync(string email, string password, string returnUrl = "/")
    {
        using var answer = await PostSignInAsync(await StartSignInAsync(returnUrl), email, password);
        return await ReturnToGatewayAsync(answer);
    }

    public Task<HttpResponseMessage> ReturnToGatewayAsync(HttpResponseMessage fromKeycloak) =>
        Gateway.GetAsync(fromKeycloak.Headers.Location!.PathAndQuery, TestContext.Current.CancellationToken);

    public void Dispose()
    {
        Gateway.Dispose();
        _keycloak.Dispose();
    }

    // Keycloak marks its cookies Secure even over the plain HTTP of the test container, where the
    // usual cookie container would not send them back.
    private sealed class CookieHandler()
        : DelegatingHandler(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
    {
        private readonly Dictionary<string, string> _cookies = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_cookies.Count > 0)
            {
                request.Headers.Add("Cookie", string.Join("; ", _cookies.Select(c => $"{c.Key}={c.Value}")));
            }

            var response = await base.SendAsync(request, cancellationToken);
            Keep(response);
            return response;
        }

        private void Keep(HttpResponseMessage response)
        {
            if (!response.Headers.TryGetValues("Set-Cookie", out var cookies))
            {
                return;
            }

            foreach (var cookie in cookies)
            {
                var pair = cookie.Split(';')[0].Split('=', 2);
                if (pair[1].Length == 0 || cookie.Contains("Max-Age=0"))
                {
                    _cookies.Remove(pair[0]);
                }
                else
                {
                    _cookies[pair[0]] = pair[1];
                }
            }
        }
    }
}
