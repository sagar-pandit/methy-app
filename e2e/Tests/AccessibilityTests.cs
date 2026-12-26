using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Methy.E2E.Tests;

/// <summary>
/// Checks every page and state against the WCAG A and AA rules that axe can test automatically,
/// and that the keyboard reaches what a visitor needs.
/// Needs only the frontend: scripts/setup-sign-in.ps1, then npm --prefix frontend/methy-app start
/// The gateway's answers are faked in the browser. Keycloak's own pages need Keycloak:
/// docker compose up --wait keycloak
/// </summary>
public partial class AccessibilityTests : IAsyncLifetime
{
    private const string BaseUrl = LocalStack.DevServer;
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

    // The last one is the no-access page, shown where a customer may not go.
    [Theory]
    [InlineData("orders", "customer", "Orders")]
    [InlineData("delivery", "driver", "Delivery")]
    [InlineData("admin", "admin", "Admin")]
    [InlineData("profile", "customer", "Account")]
    [InlineData("no-access", "customer", "No access")]
    [InlineData("admin", "customer", "No access")]
    [InlineData("sign-in-problem", "customer", "Sign-in problem")]
    public async Task Page_HasNoAccessibilityViolations(string path, string role, string heading)
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await FakeSessionAsync(page, signedIn: true, role);
        await FakeAccountAsync(page, status: 200);
        await FakeOrdersAsync(page, OrderList(1));
        await page.GotoAsync($"{BaseUrl}/{path}");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true })).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    [Theory]
    [InlineData(false, "Sign in")]
    [InlineData(true, "Sign out")]
    public async Task The_header_has_no_violations_signed_in_and_out(bool signedIn, string button)
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.RouteAsync(Api, route => AnswerAsync(route, 200, Listing(1)));
        await FakeSessionAsync(page, signedIn);
        await page.GotoAsync($"{BaseUrl}/restaurants");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = button, Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText("Page 1 of 3")).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    [Fact]
    public async Task The_header_has_no_violations_when_sign_in_is_unavailable()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.RouteAsync(Api, route => AnswerAsync(route, 200, Listing(1)));
        await page.RouteAsync("**/api/v1/session", route => AnswerAsync(route, 503, new { }));
        await page.GotoAsync($"{BaseUrl}/restaurants");
        await Expect(page.GetByText("Sign-in unavailable")).ToBeVisibleAsync();
        // Browsing keeps working.
        await Expect(page.GetByText("Page 1 of 3")).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    [Theory]
    [InlineData(200, "customer@methy.local")]
    [InlineData(500, "Something went wrong.")]
    public async Task The_account_page_and_its_problem_state_have_no_violations(int status, string expected)
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await FakeSessionAsync(page, signedIn: true);
        await FakeAccountAsync(page, status);
        await page.GotoAsync($"{BaseUrl}/profile");
        await Expect(page.GetByText(expected)).ToBeVisibleAsync();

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
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.RouteAsync(Api, route => AnswerAsync(route, status, Body(answer)));
        await page.GotoAsync($"{BaseUrl}/{path}");
        await Expect(page.GetByText(expected)).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    [Fact]
    public async Task The_loading_state_has_no_violations()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        // No answer, so the page keeps loading.
        await page.RouteAsync(Api, _ => Task.CompletedTask);
        await page.GotoAsync($"{BaseUrl}/restaurants");
        await Expect(page.GetByRole(AriaRole.Progressbar, new() { Name = "Loading" })).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    [Fact]
    public async Task The_paging_works_with_the_keyboard()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.RouteAsync(Api, route =>
            AnswerAsync(route, 200, Listing(route.Request.Url.Contains("page=2") ? 2 : 1)));
        await page.GotoAsync($"{BaseUrl}/restaurants");
        await Expect(page.GetByText("Page 1 of 3")).ToBeVisibleAsync();

        await page.PressWithKeyboardAsync("Next");
        await Expect(page.GetByText("Page 2 of 3")).ToBeVisibleAsync();
        await ExpectFocusThenTabToTheListAsync(page, Heading(page));

        await page.PressWithKeyboardAsync("Previous");
        await Expect(page.GetByText("Page 1 of 3")).ToBeVisibleAsync();
        await ExpectFocusThenTabToTheListAsync(page, Heading(page));
    }

    [Fact]
    public async Task Try_again_works_with_the_keyboard_and_keeps_the_app_loaded()
    {
        var status = 500;
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.RouteAsync(Api, route => AnswerAsync(route, status, Listing(1)));
        await page.GotoAsync($"{BaseUrl}/restaurants");
        await Expect(page.GetByText("Something went wrong.")).ToBeVisibleAsync();
        // A reload of the app would lose this.
        await page.EvaluateAsync("() => window.stillLoaded = true");

        status = 200;
        await page.PressWithKeyboardAsync("Try again");

        await Expect(page.GetByText("Page 1 of 3")).ToBeVisibleAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => window.stillLoaded === true"));
        await ExpectFocusThenTabToTheListAsync(page, page.Locator("app-request-status"));
    }

    // Keycloak's standard pages are part of signing in, so they are held to the same rules (FR-020).
    [Theory]
    [InlineData("login", "Sign In")]
    [InlineData("create", "Register")]
    public async Task Keycloaks_pages_have_no_violations(string prompt, string button)
    {
        var page = await OpenKeycloakAsync(prompt);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = button })).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    // An unknown address gives the same answer as a wrong password, and locks no sample account.
    [Fact]
    public async Task A_refused_sign_in_works_with_the_keyboard_and_has_no_violations()
    {
        var page = await OpenKeycloakAsync("login");

        await page.TypeWithKeyboardAsync("#username", "nobody@methy.local");
        await page.TypeWithKeyboardAsync("#password", "Wrong-Password-1");
        await page.PressWithKeyboardAsync("Sign In");

        await Expect(page.GetByText("Invalid username or password.")).ToBeVisibleAsync();
        await ExpectNoViolationsAsync(page);
    }

    [Fact]
    public async Task A_refused_registration_works_with_the_keyboard_and_has_no_violations()
    {
        var page = await OpenKeycloakAsync("create");

        await page.TypeWithKeyboardAsync("#email", "keyboard@methy.local");
        await page.TypeWithKeyboardAsync("#password", "short");
        await page.TypeWithKeyboardAsync("#password-confirm", "short");
        await page.TypeWithKeyboardAsync("#firstName", "Key");
        await page.TypeWithKeyboardAsync("#lastName", "Board");
        await page.PressWithKeyboardAsync("Register");

        await Expect(page.GetByText("Invalid password: minimum length 12.")).ToBeVisibleAsync();
        await ExpectNoViolationsAsync(page);
    }

    // Opens a page as the gateway would. No code is ever exchanged, so any PKCE challenge will do.
    private async Task<IPage> OpenKeycloakAsync(string prompt)
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync(
            $"{LocalStack.Keycloak}/realms/methy/protocol/openid-connect/auth"
            + "?client_id=methy-gateway&response_type=code&scope=openid"
            + $"&redirect_uri={Uri.EscapeDataString($"{LocalStack.Gateway}/signin-oidc")}"
            + "&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256"
            + $"&prompt={prompt}");
        return page;
    }

    private static async Task ExpectNoViolationsAsync(IPage page)
    {
        // Something half faded in has too little contrast for that moment. A spinner never finishes.
        await page.WaitForFunctionAsync("() => document.getAnimations().every(animation => "
            + "animation.playState === 'finished' || animation.effect.getTiming().iterations === Infinity)");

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

    // A route added later wins, so these answer even where all of "/api" is faked.
    private static Task FakeSessionAsync(IPage page, bool signedIn, string role = "customer") =>
        page.RouteAsync("**/api/v1/session", route => route.FulfillAsync(new()
        {
            Json = signedIn
                ? new { isSignedIn = true, name = "Asha Rao", roles = new[] { role } }
                : (object)new { isSignedIn = false },
        }));

    private static Task FakeAccountAsync(IPage page, int status) =>
        page.RouteAsync("**/api/v1/me", route => AnswerAsync(
            route, status, new { name = "Asha Rao", email = "customer@methy.local", roles = new[] { "customer" } }));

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
