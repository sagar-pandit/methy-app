using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Methi.E2E.Tests;

/// <summary>
/// Creating an account (spec.md, Story 2). Needs the local stack: docker compose up.
/// Each run leaves a new account behind in the local Keycloak.
/// </summary>
public class RegistrationTests : IAsyncLifetime
{
    private const string Password = "A-Long-Enough-Password-1";
    private const string Gateway = LocalStack.Gateway;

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

    [Fact]
    public async Task A_visitor_creates_an_account_and_is_signed_in_as_a_customer()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/restaurants?page=2");
        var email = NewEmail();

        await RegisterAsync(page, email, Password);

        await Expect(page).ToHaveURLAsync($"{Gateway}/restaurants?page=2");
        await page.GetByRole(AriaRole.Link, new() { Name = "New Visitor" }).ClickAsync();
        await Expect(page.Locator("app-profile-page dd")).ToHaveTextAsync(["New Visitor", email, "customer"]);
    }

    [Fact]
    public async Task An_email_address_with_an_account_is_refused_with_a_way_to_sign_in()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/restaurants");

        await RegisterAsync(page, "customer@methi.local", Password);

        await Expect(page.GetByText("This email is already associated with an existing account.")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Back to Login" }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Sign In", Exact = true })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_password_that_breaks_a_rule_is_refused_and_the_rule_is_named()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/restaurants");

        await RegisterAsync(page, NewEmail(), "Short-pw-1");

        await Expect(page.GetByText("Invalid password: minimum length 12.")).ToBeVisibleAsync();
        Assert.StartsWith(LocalStack.Keycloak, page.Url);
    }

    private static string NewEmail() => $"new-{Guid.NewGuid():N}@methi.local";

    private static async Task RegisterAsync(IPage page, string email, string password)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();
        await page.Locator("#email").FillAsync(email);
        await page.Locator("#password").FillAsync(password);
        await page.Locator("#password-confirm").FillAsync(password);
        await page.Locator("#firstName").FillAsync("New");
        await page.Locator("#lastName").FillAsync("Visitor");
        await page.GetByRole(AriaRole.Button, new() { Name = "Register" }).ClickAsync();
    }
}
