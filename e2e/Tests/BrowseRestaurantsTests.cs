using System.Diagnostics;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Methi.E2E.Tests;

/// <summary>
/// A visitor browsing without signing in. Needs the local stack with its sample data
/// (docker compose up), whose gateway also serves the app. See <see cref="LocalStack"/>.
/// </summary>
public class BrowseRestaurantsTests : IAsyncLifetime
{
    private const string BaseUrl = LocalStack.Gateway;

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
    public async Task A_visitor_can_page_through_every_restaurant_and_back()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{BaseUrl}/restaurants");

        var first = await ReadLinksAsync(page, 1);
        await ClickAsync(page, "Next");
        var second = await ReadLinksAsync(page, 2);
        await ClickAsync(page, "Next");
        var third = await ReadLinksAsync(page, 3);

        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Next" })).ToBeDisabledAsync();
        Assert.Equal((20, 20, 10), (first.Length, second.Length, third.Length));
        Assert.Equal(50, first.Concat(second).Concat(third).Distinct().Count());

        await ClickAsync(page, "Previous");
        Assert.Equal(second, await ReadLinksAsync(page, 2));
        await ClickAsync(page, "Previous");
        Assert.Equal(first, await ReadLinksAsync(page, 1));
    }

    [Fact]
    public async Task A_visitor_can_open_a_restaurant_and_reload_its_address()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{BaseUrl}/restaurants");
        await Expect(page.GetByText("Page 1 of 3")).ToBeVisibleAsync();
        var link = page.GetByRole(AriaRole.Navigation, new() { Name = "Restaurants" })
            .GetByRole(AriaRole.Link).First;
        var address = await link.GetAttributeAsync("href");
        var name = await link.Locator("[matListItemTitle]").InnerTextAsync();

        // One selection reaches the menu; SC-001 allows two.
        await link.ClickAsync();
        await ExpectRestaurantAsync(page, name);
        await Expect(page).ToHaveURLAsync($"{BaseUrl}{address}");

        await page.ReloadAsync();
        await ExpectRestaurantAsync(page, name);
    }

    // SC-002: 95% of list and menu pages show their content within 1 second.
    [Fact]
    public async Task Pages_show_their_content_within_a_second()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{BaseUrl}/restaurants");
        var link = page.GetByRole(AriaRole.Navigation, new() { Name = "Restaurants" })
            .GetByRole(AriaRole.Link).First;
        var address = await link.GetAttributeAsync("href");

        await ExpectFastLoadsAsync(page, $"{BaseUrl}/restaurants", page.GetByText("Page 1 of 3"));
        await ExpectFastLoadsAsync(page, $"{BaseUrl}{address}",
            page.GetByRole(AriaRole.Heading, new() { Name = "Menu" }));
    }

    // Loads the address 20 times, so one slow load is allowed.
    private static async Task ExpectFastLoadsAsync(IPage page, string url, ILocator content)
    {
        var times = new List<long>();
        for (var load = 0; load < 20; load++)
        {
            var clock = Stopwatch.StartNew();
            await page.GotoAsync(url);
            await content.WaitForAsync();
            times.Add(clock.ElapsedMilliseconds);
        }

        TestContext.Current.TestOutputHelper?.WriteLine($"{url}: {string.Join(", ", times)} ms");
        Assert.True(times.Count(time => time <= 1000) >= 19,
            $"Too slow: {url} took {string.Join(", ", times)} ms.");
    }

    private static async Task ExpectRestaurantAsync(IPage page, string name)
    {
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync(name);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Menu" })).ToBeVisibleAsync();
    }

    private static Task ClickAsync(IPage page, string button) =>
        page.GetByRole(AriaRole.Button, new() { Name = button }).ClickAsync();

    // Waits for the page to show, then returns the address of each restaurant on it.
    private static async Task<string[]> ReadLinksAsync(IPage page, int number)
    {
        await Expect(page.GetByText($"Page {number} of 3")).ToBeVisibleAsync();
        return await page.GetByRole(AriaRole.Navigation, new() { Name = "Restaurants" })
            .GetByRole(AriaRole.Link)
            .EvaluateAllAsync<string[]>("links => links.map(link => link.getAttribute('href'))");
    }
}
