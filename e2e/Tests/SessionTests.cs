using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Methi.E2E.Tests;

/// <summary>
/// Noticing that a session has ended (spec.md, Story 4). Needs the local stack: docker compose up.
/// The time limits and token renewal are tested against the gateway, where the clock can be moved.
/// </summary>
public class SessionTests : IAsyncLifetime
{
    private const string Customer = "customer@methi.local";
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
    public async Task When_the_session_has_ended_signing_in_again_returns_to_the_same_page()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/restaurants");
        await LocalStack.SignInFromTheHeaderAsync(page, Customer);
        // To the gateway, a browser without its cookie is one whose session has ended.
        await page.Context.ClearCookiesAsync(new() { Name = "__Host-methi-session" });

        await page.GetByRole(AriaRole.Link, new() { Name = "Asha Rao" }).ClickAsync();
        // Keycloak still knows who this is, so it asks for the password only. It does ask.
        await Expect(page.GetByText("Please re-authenticate to continue")).ToBeVisibleAsync();
        await page.Locator("#password").FillAsync(LocalStack.SamplePassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign In", Exact = true }).ClickAsync();

        await Expect(page).ToHaveURLAsync($"{Gateway}/profile");
        await Expect(page.Locator("app-profile-page dd").First).ToHaveTextAsync("Asha Rao");
    }

    [Fact]
    public async Task Signing_out_in_one_tab_is_noticed_in_another()
    {
        await using var context = await _browser.NewContextAsync(new() { IgnoreHTTPSErrors = true });
        var first = await context.NewPageAsync();
        await first.GotoAsync($"{Gateway}/restaurants");
        await LocalStack.SignInFromTheHeaderAsync(first, Customer);
        var second = await context.NewPageAsync();
        await second.GotoAsync($"{Gateway}/restaurants");
        await second.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Expect(second.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true })).ToBeVisibleAsync();

        await first.GetByRole(AriaRole.Link, new() { Name = "Asha Rao" }).ClickAsync();

        await Expect(first.Locator("#password")).ToBeVisibleAsync();
        Assert.StartsWith(LocalStack.Keycloak, first.Url);
    }

    [Fact]
    public async Task The_problem_page_offers_to_sign_in_again()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/sign-in-problem");

        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in again" }).ClickAsync();
        await LocalStack.FillSignInAsync(page, Customer, LocalStack.SamplePassword);

        await Expect(page).ToHaveURLAsync($"{Gateway}/restaurants");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Sign out" })).ToBeVisibleAsync();
    }
}
