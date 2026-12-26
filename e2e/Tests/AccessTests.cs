using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Methi.E2E.Tests;

/// <summary>
/// Only the right people get in (spec.md, Story 3 and FR-012). Needs the local stack:
/// docker compose up. See <see cref="LocalStack"/>.
/// </summary>
public class AccessTests : IAsyncLifetime
{
    private const string Gateway = LocalStack.Gateway;

    // The Ordering service itself, which is reachable only from this machine.
    private const string Ordering = "http://127.0.0.1:5003";

    private static readonly (string Path, string Heading, string? Role)[] ProtectedPages =
    [
        ("profile", "Account", null),
        ("orders", "Orders", "customer"),
        ("delivery", "Delivery", "driver"),
        ("admin", "Admin", "admin"),
    ];

    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;

    public async ValueTask InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _browser.DisposeAsync();
        _playwright.Dispose();
        GC.SuppressFinalize(this);
    }

    [Theory]
    [InlineData("customer@methi.local", "customer")]
    [InlineData("staff@methi.local", "restaurant-staff")]
    [InlineData("driver@methi.local", "driver")]
    [InlineData("admin@methi.local", "admin")]
    [InlineData("multi@methi.local", "customer,driver")]
    public async Task A_signed_in_user_opens_only_what_their_roles_allow(string email, string roles)
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/restaurants");
        await LocalStack.SignInFromTheHeaderAsync(page, email);

        foreach (var (path, heading, role) in ProtectedPages)
        {
            await page.GotoAsync($"{Gateway}/{path}");

            var allowed = role is null || roles.Split(',').Contains(role);
            await ExpectHeadingAsync(page, allowed ? heading : "No access");
            // Refused or not, nobody is asked to sign in again, and the address stays.
            await Expect(page).ToHaveURLAsync($"{Gateway}/{path}");
        }
    }

    [Theory]
    [InlineData("profile")]
    [InlineData("orders")]
    [InlineData("delivery")]
    [InlineData("admin")]
    public async Task A_visitor_is_asked_to_sign_in(string path)
    {
        var page = await LocalStack.OpenPageAsync(_browser);

        await page.GotoAsync($"{Gateway}/{path}");

        // The way to Keycloak takes longer than an assertion's usual wait while the whole suite runs.
        await Expect(page.Locator("#username")).ToBeVisibleAsync(new() { Timeout = 30_000 });
        Assert.StartsWith(LocalStack.Keycloak, page.Url);
    }

    [Fact]
    public async Task After_signing_in_the_visitor_lands_on_the_page_they_asked_for()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/orders");

        await LocalStack.FillSignInAsync(page, "customer@methi.local", LocalStack.SamplePassword);

        await ExpectHeadingAsync(page, "Orders");
        await Expect(page).ToHaveURLAsync($"{Gateway}/orders");
    }

    [Theory]
    [InlineData(Gateway, null, null)]
    [InlineData(Gateway, "Cookie", "__Host-methi-session=forged")]
    [InlineData(Gateway, "Authorization", "Bearer forged.proof.of-identity")]
    [InlineData(Ordering, null, null)]
    [InlineData(Ordering, "Authorization", "Bearer forged.proof.of-identity")]
    public async Task A_protected_request_without_proof_of_identity_is_refused(
        string address, string? header, string? value)
    {
        var api = await _playwright.APIRequest.NewContextAsync(new() { IgnoreHTTPSErrors = true });
        var headers = header is null ? [] : new Dictionary<string, string> { [header] = value! };

        var response = await api.GetAsync($"{address}/api/v1/me", new() { Headers = headers, MaxRedirects = 0 });

        Assert.Equal(401, response.Status);
        await api.DisposeAsync();
    }

    // Another site's form. The cookie is not sent from another site at all, and from another
    // address on the same machine it is, so there the token is what refuses the request.
    [Theory]
    [InlineData("https://evil.example", 302)]
    [InlineData("https://localhost:4999", 403)]
    public async Task A_form_posted_from_another_origin_does_not_sign_the_user_out(string origin, int status)
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/restaurants");
        await LocalStack.SignInFromTheHeaderAsync(page, "customer@methi.local");
        await page.RouteAsync($"{origin}/**", route => route.FulfillAsync(new()
        {
            ContentType = "text/html",
            Body = $"""<form method="post" action="{Gateway}/auth/logout"><button>Win a prize</button></form>""",
        }));
        await page.GotoAsync($"{origin}/");

        var response = await page.RunAndWaitForResponseAsync(
            () => page.GetByRole(AriaRole.Button, new() { Name = "Win a prize" }).ClickAsync(),
            answer => answer.Url == $"{Gateway}/auth/logout");

        Assert.Equal(status, response.Status);
        await page.GotoAsync($"{Gateway}/profile");
        await ExpectHeadingAsync(page, "Account");
    }

    private static Task ExpectHeadingAsync(IPage page, string heading) =>
        Expect(page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true })).ToBeVisibleAsync();
}
