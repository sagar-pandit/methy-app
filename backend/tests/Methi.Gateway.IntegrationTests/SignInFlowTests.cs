using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Methi.Gateway.IntegrationTests;

public class SignInFlowTests(SignInStackFixture stack)
{
    private const string Refusal = "Invalid username or password.";

    [Fact]
    public async Task A_user_signs_in_and_returns_to_the_page_they_were_on()
    {
        await using var gateway = stack.CreateGateway();
        using var browser = new KeycloakForms(gateway);

        using var landed = await browser.SignInAsync(
            "customer@methi.local", SignInStackFixture.SamplePassword, "/restaurants?page=2");

        Assert.Equal("/restaurants?page=2", landed.Headers.Location!.OriginalString);
        var session = await GetSessionAsync(browser);
        Assert.True(session.GetProperty("isSignedIn").GetBoolean());
        Assert.Equal("Asha Rao", session.GetProperty("name").GetString());
        Assert.Equal("customer", session.GetProperty("roles").EnumerateArray().Single().GetString());
    }

    [Fact]
    public async Task After_signing_out_the_old_cookie_is_useless_and_Keycloak_asks_for_the_password_again()
    {
        await using var gateway = stack.CreateGateway();
        using var browser = new KeycloakForms(gateway);
        using var landed = await browser.SignInAsync("staff@methi.local", SignInStackFixture.SamplePassword);
        var oldCookie = SessionCookie(landed);
        // Keycloak still knows this browser, so it answers without a form.
        Assert.StartsWith("https://localhost:5001/signin-oidc", (await browser.FollowAsync(Authorize())).OriginalString);

        await SignOutAsync(browser);

        Assert.True((await browser.OpenAsync(Authorize())).AsksForThePassword);
        using var thief = gateway.CreateClient();
        thief.DefaultRequestHeaders.Add("Cookie", oldCookie);
        var session = await thief.GetFromJsonAsync<JsonElement>(
            new Uri(SignInStackFixture.GatewayAddress, "/api/v1/session"), TestContext.Current.CancellationToken);
        Assert.False(session.GetProperty("isSignedIn").GetBoolean());
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_email_give_the_same_answer()
    {
        var email = $"wrong-{Guid.NewGuid():N}@methi.local";
        await stack.Admin.CreateAccountAsync(email, "customer");
        await using var gateway = stack.CreateGateway();
        using var browser = new KeycloakForms(gateway);

        foreach (var (name, password) in new[]
        {
            (email, "Not-The-Password-1"),
            ("nobody@methi.local", SignInStackFixture.SamplePassword),
        })
        {
            using var answer = await browser.PostSignInAsync(await browser.StartSignInAsync(), name, password);

            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            Assert.Contains(Refusal, await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        Assert.False((await GetSessionAsync(browser)).GetProperty("isSignedIn").GetBoolean());
    }

    // Asks Keycloak directly, without the gateway's "prompt=login", to see whether it still has a session.
    private Uri Authorize() => new(
        $"{stack.Authority}/protocol/openid-connect/auth?client_id=methi-gateway&response_type=code&scope=openid"
        + $"&redirect_uri={Uri.EscapeDataString("https://localhost:5001/signin-oidc")}"
        + "&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256");

    private static async Task SignOutAsync(KeycloakForms browser)
    {
        using var session = await browser.Gateway.GetAsync("/api/v1/session", TestContext.Current.CancellationToken);
        var token = session.Headers.GetValues("Set-Cookie")
            .Single(cookie => cookie.StartsWith("XSRF-TOKEN=")).Split(';')[0].Split('=', 2)[1];
        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/logout");
        request.Headers.Add("X-XSRF-TOKEN", token);

        using var signOut = await browser.Gateway.SendAsync(request, TestContext.Current.CancellationToken);
        var back = await browser.FollowAsync(signOut.Headers.Location!);
        using var landed = await browser.Gateway.GetAsync(back.PathAndQuery, TestContext.Current.CancellationToken);
        Assert.Equal("/", landed.Headers.Location!.OriginalString);
    }

    private static string SessionCookie(HttpResponseMessage response) => response.Headers.GetValues("Set-Cookie")
        .Single(cookie => cookie.StartsWith("__Host-methi-session=")).Split(';')[0];

    private static Task<JsonElement> GetSessionAsync(KeycloakForms browser) =>
        browser.Gateway.GetFromJsonAsync<JsonElement>("/api/v1/session", TestContext.Current.CancellationToken);
}
