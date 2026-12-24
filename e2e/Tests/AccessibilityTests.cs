using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using Xunit;

namespace Methy.E2E.Tests;

/// <summary>
/// Checks every page against the WCAG A and AA rules that axe can test automatically.
/// Needs only the frontend: npm --prefix frontend/methy-app start
/// </summary>
public class AccessibilityTests : IAsyncLifetime
{
    private const string BaseUrl = "http://localhost:4200";

    private static readonly AxeRunOptions WcagRules = new()
    {
        RunOnly = RunOnlyOptions.Tags("wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"),
    };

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
    [InlineData("restaurants")]
    [InlineData("orders")]
    [InlineData("delivery")]
    [InlineData("admin")]
    [InlineData("profile")]
    public async Task Page_HasNoAccessibilityViolations(string path)
    {
        var page = await _browser.NewPageAsync();
        await page.GotoAsync($"{BaseUrl}/{path}");
        await page.GetByRole(AriaRole.Heading).First.WaitForAsync();

        var result = await page.RunAxe(WcagRules);

        Assert.Empty(result.Violations.Select(violation => $"{violation.Id}: {violation.Help}"));
    }
}
