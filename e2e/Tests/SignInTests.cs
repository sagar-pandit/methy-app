using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Methy.E2E.Tests;

/// <summary>
/// Signing in and out (spec.md, Story 1). Needs the local stack: docker compose up.
/// See <see cref="LocalStack"/>.
/// </summary>
public class SignInTests : IAsyncLifetime
{
    private const string Customer = "customer@methy.local";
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
    public async Task A_visitor_signs_in_and_returns_to_the_page_they_were_on()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/restaurants?page=2");

        await LocalStack.SignInFromTheHeaderAsync(page, Customer);

        await Expect(page).ToHaveURLAsync($"{Gateway}/restaurants?page=2");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Asha Rao" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Wrong_details_stay_on_the_sign_in_page_without_saying_whether_the_account_exists()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/restaurants");
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();

        await LocalStack.FillSignInAsync(page, "nobody@methy.local", "Not-The-Password-1");

        await Expect(page.GetByText("Invalid username or password.")).ToBeVisibleAsync();
        Assert.StartsWith(LocalStack.Keycloak, page.Url);
    }

    [Fact]
    public async Task The_account_page_shows_the_users_details_after_a_reload_and_in_a_new_tab()
    {
        // A page opened straight from the browser cannot have a second tab beside it.
        await using var context = await _browser.NewContextAsync(new() { IgnoreHTTPSErrors = true });
        var page = await context.NewPageAsync();
        await page.GotoAsync($"{Gateway}/profile");
        await LocalStack.FillSignInAsync(page, Customer, LocalStack.SamplePassword);
        await ExpectAccountAsync(page);

        await page.ReloadAsync();
        await ExpectAccountAsync(page);
        var tab = await context.NewPageAsync();
        await tab.GotoAsync($"{Gateway}/profile");
        await ExpectAccountAsync(tab);
    }

    [Fact]
    public async Task After_signing_out_the_account_page_asks_for_the_details_again()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/restaurants");
        await LocalStack.SignInFromTheHeaderAsync(page, Customer);

        await page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Expect(page).ToHaveURLAsync($"{Gateway}/restaurants");
        await page.GotoAsync($"{Gateway}/profile");

        await Expect(page.Locator("#password")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task An_http_address_is_moved_to_the_secure_one()
    {
        var page = await LocalStack.OpenPageAsync(_browser);

        var response = await page.GotoAsync("http://localhost:5000/restaurants");

        await Expect(page).ToHaveURLAsync($"{Gateway}/restaurants");
        Assert.Equal(308, (await response!.Request.RedirectedFrom!.ResponseAsync())!.Status);
    }

    [Fact]
    public async Task Signing_in_and_out_works_with_the_keyboard_alone()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/restaurants");

        await page.PressWithKeyboardAsync("Sign in");
        await page.TypeWithKeyboardAsync("#username", Customer);
        await page.TypeWithKeyboardAsync("#password", LocalStack.SamplePassword);
        await page.PressWithKeyboardAsync("Sign In");
        await page.PressWithKeyboardAsync("Sign out");

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true })).ToBeVisibleAsync();
    }

    // SC-004: nothing that the services accept is kept where a script could read it.
    [Fact]
    public async Task The_browser_keeps_no_token_that_scripts_can_read()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/profile");
        await LocalStack.FillSignInAsync(page, Customer, LocalStack.SamplePassword);
        await ExpectAccountAsync(page);

        var storage = await page.EvaluateAsync<string>(
            "() => JSON.stringify(localStorage) + JSON.stringify(sessionStorage)");
        var cookies = await page.EvaluateAsync<string>("() => document.cookie");

        Assert.Equal("{}{}", storage);
        Assert.Equal(["XSRF-TOKEN"], cookies.Split("; ").Select(cookie => cookie.Split('=')[0]));
    }

    private static async Task ExpectAccountAsync(IPage page)
    {
        var account = page.Locator("app-profile-page dd");
        await Expect(account).ToHaveTextAsync(["Asha Rao", Customer, "customer"]);
    }
}
