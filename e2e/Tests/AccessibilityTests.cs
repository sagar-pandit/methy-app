using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Methy.E2E.Tests;

/// <summary>
/// Checks every page and state against the WCAG A and AA rules that axe can test automatically,
/// and that the keyboard reaches what a visitor needs.
/// Needs only the frontend: npm --prefix frontend/methy-app start
/// The gateway's answers are faked in the browser.
/// </summary>
public class AccessibilityTests : IAsyncLifetime
{
    private const string BaseUrl = "http://localhost:4200";
    private const string Api = "**/api/**";
    private const string RestaurantPath = "restaurants/10000000-0000-0000-0000-000000000001";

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
    [InlineData("orders")]
    [InlineData("delivery")]
    [InlineData("admin")]
    [InlineData("profile")]
    public async Task Page_HasNoAccessibilityViolations(string path)
    {
        var page = await _browser.NewPageAsync();
        await page.GotoAsync($"{BaseUrl}/{path}");
        await page.GetByRole(AriaRole.Heading).First.WaitForAsync();

        await ExpectNoViolationsAsync(page);
    }

    [Theory]
    [InlineData("restaurants", 200, "list", "Page 1 of 3")]
    [InlineData("restaurants", 200, "no restaurants", "No restaurants are available.")]
    [InlineData("restaurants?page=999", 200, "past the end", "There are no restaurants on this page.")]
    [InlineData(RestaurantPath, 200, "restaurant", "Unavailable")]
    [InlineData(RestaurantPath, 200, "empty menu", "This restaurant has no menu yet.")]
    [InlineData(RestaurantPath, 404, "problem", "Not found.")]
    [InlineData("restaurants", 429, "problem", "Too many requests.")]
    [InlineData("restaurants", 500, "problem", "Something went wrong.")]
    public async Task Restaurant_pages_and_states_have_no_violations(
        string path, int status, string answer, string expected)
    {
        var page = await _browser.NewPageAsync();
        await page.RouteAsync(Api, route => AnswerAsync(route, status, Body(answer)));
        await page.GotoAsync($"{BaseUrl}/{path}");
        await Expect(page.GetByText(expected)).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    [Fact]
    public async Task The_loading_state_has_no_violations()
    {
        var page = await _browser.NewPageAsync();
        // No answer, so the page keeps loading.
        await page.RouteAsync(Api, _ => Task.CompletedTask);
        await page.GotoAsync($"{BaseUrl}/restaurants");
        await Expect(page.GetByRole(AriaRole.Progressbar, new() { Name = "Loading" })).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    [Fact]
    public async Task The_paging_works_with_the_keyboard()
    {
        var page = await _browser.NewPageAsync();
        await page.RouteAsync(Api, route =>
            AnswerAsync(route, 200, Listing(route.Request.Url.Contains("page=2") ? 2 : 1)));
        await page.GotoAsync($"{BaseUrl}/restaurants");
        await Expect(page.GetByText("Page 1 of 3")).ToBeVisibleAsync();

        await PressWithKeyboardAsync(page, "Next");
        await Expect(page.GetByText("Page 2 of 3")).ToBeVisibleAsync();
        await ExpectFocusThenTabToTheListAsync(page, Heading(page));

        await PressWithKeyboardAsync(page, "Previous");
        await Expect(page.GetByText("Page 1 of 3")).ToBeVisibleAsync();
        await ExpectFocusThenTabToTheListAsync(page, Heading(page));
    }

    [Fact]
    public async Task Try_again_works_with_the_keyboard_and_keeps_the_app_loaded()
    {
        var status = 500;
        var page = await _browser.NewPageAsync();
        await page.RouteAsync(Api, route => AnswerAsync(route, status, Listing(1)));
        await page.GotoAsync($"{BaseUrl}/restaurants");
        await Expect(page.GetByText("Something went wrong.")).ToBeVisibleAsync();
        // A reload of the app would lose this.
        await page.EvaluateAsync("() => window.stillLoaded = true");

        status = 200;
        await PressWithKeyboardAsync(page, "Try again");

        await Expect(page.GetByText("Page 1 of 3")).ToBeVisibleAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => window.stillLoaded === true"));
        await ExpectFocusThenTabToTheListAsync(page, page.Locator("app-request-status"));
    }

    private static async Task ExpectNoViolationsAsync(IPage page)
    {
        var result = await page.RunAxe(WcagRules);

        Assert.Empty(result.Violations.Select(violation => $"{violation.Id}: {violation.Help}"));
    }

    private static ILocator Heading(IPage page) =>
        page.GetByRole(AriaRole.Heading, new() { Name = "Restaurants" });

    // Focus stays above the new content rather than falling to the document, and Tab moves into it.
    private static async Task ExpectFocusThenTabToTheListAsync(IPage page, ILocator focused)
    {
        await Expect(focused).ToBeFocusedAsync();

        await page.Keyboard.PressAsync("Tab");

        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "Dosa Corner" })).ToBeFocusedAsync();
    }

    // Tabs to the button, as a visitor without a mouse would, then presses Enter.
    private static async Task PressWithKeyboardAsync(IPage page, string name)
    {
        var button = page.GetByRole(AriaRole.Button, new() { Name = name });
        await Expect(button).ToBeEnabledAsync();
        for (var tab = 0; tab < 20; tab++)
        {
            await page.Keyboard.PressAsync("Tab");
            if (await button.EvaluateAsync<bool>("element => element === document.activeElement"))
            {
                await page.Keyboard.PressAsync("Enter");
                return;
            }
        }

        Assert.Fail($"The keyboard never reaches \"{name}\".");
    }

    private static Task AnswerAsync(IRoute route, int status, object body) =>
        route.FulfillAsync(new()
        {
            Status = status,
            Headers = new Dictionary<string, string> { ["Retry-After"] = "60" },
            Json = status == 200 ? body : new { title = "Failed", status },
        });

    private static object Body(string answer) => answer switch
    {
        "no restaurants" => new { items = Array.Empty<object>(), page = 1, pageSize = 20, totalCount = 0 },
        "past the end" => new { items = Array.Empty<object>(), page = 999, pageSize = 20, totalCount = 50 },
        "restaurant" => Restaurant(Menu()),
        "empty menu" => Restaurant([]),
        _ => Listing(1),
    };

    private static object Listing(int page) => new
    {
        items = new[]
        {
            new { id = "a1", name = "Dosa Corner", cuisine = "South Indian", isOpen = true },
            new { id = "b2", name = "Night Owl Noodles", cuisine = "Chinese", isOpen = false },
        },
        page,
        pageSize = 20,
        totalCount = 50,
    };

    private static object Restaurant(object[] menuSections) => new
    {
        id = "a1",
        name = "Dosa Corner",
        cuisine = "South Indian",
        isOpen = false,
        address = new { line = "5 Anna Salai", city = "Chennai", pincode = "600002" },
        openingPeriods = new[] { new { day = "Friday", opensAt = "18:00:00", closesAt = "02:00:00" } },
        menuSections,
    };

    private static object[] Menu() =>
    [
        new
        {
            id = "s1",
            name = "Mains",
            items = new[]
            {
                new
                {
                    id = "i1",
                    name = "Family Thali",
                    description = "Complete meal for four",
                    price = 1250,
                    isVegetarian = true,
                    isAvailable = true,
                },
                new
                {
                    id = "i2",
                    name = "Egg Curry",
                    description = "",
                    price = 190,
                    isVegetarian = false,
                    isAvailable = false,
                },
            },
        },
    ];
}
