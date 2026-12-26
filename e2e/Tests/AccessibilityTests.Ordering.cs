using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Methi.E2E.Tests;

/// <summary>The basket, checkout and order pages, held to the same rules (FR-030, SC-008).</summary>
public partial class AccessibilityTests
{
    private const string Basket = "**/api/v1/basket";
    private const string Orders = "**/api/v1/orders**";
    private const string OrderPath = "orders/30000000-0000-0000-0000-000000000001";

    [Theory]
    [InlineData("filled", "Check out")]
    [InlineData("problems", "Unavailable. Remove it to check out.")]
    [InlineData("empty", "Your basket is empty.")]
    public async Task The_basket_page_and_its_states_have_no_violations(string state, string expected)
    {
        var page = await OpenAsCustomerAsync();
        await page.RouteAsync(Basket, route => AnswerAsync(route, 200, BasketOf(state)));
        await page.GotoAsync($"{BaseUrl}/basket");
        await Expect(page.GetByText(expected, new() { Exact = true })).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    [Fact]
    public async Task The_question_about_replacing_a_basket_has_no_violations()
    {
        var page = await OpenAsCustomerAsync();
        await page.RouteAsync(Api, route => AnswerAsync(route, 200, Restaurant(Menu())));
        await FakeSessionAsync(page, signedIn: true);
        await page.RouteAsync(Basket, route => AnswerAsync(route, 200, BasketOf("filled")));
        await page.RouteAsync($"{Basket}/items/*", route => RefuseAsync(route, "other-restaurant"));
        await page.GotoAsync($"{BaseUrl}/{RestaurantPath}");

        await page.PressWithKeyboardAsync("Add to basket: Family Thali");
        await Expect(page.GetByRole(AriaRole.Dialog)).ToContainTextAsync("Replace your basket?");
        // The dialog's text is there before it has faded in.
        await Expect(page.Locator(".mat-mdc-dialog-inner-container")).ToHaveCSSAsync("opacity", "1");

        await ExpectNoViolationsAsync(page);
    }

    [Fact]
    public async Task Checkout_and_its_refusal_work_with_the_keyboard_and_have_no_violations()
    {
        var page = await OpenAsCustomerAsync();
        await page.RouteAsync(Basket, route => AnswerAsync(route, 200, BasketOf("filled")));
        await page.RouteAsync(Orders, route => RefuseAsync(route, "price-changed",
            new { itemId = "i1", name = "Family Thali", oldPrice = 1250, newPrice = 1300 }));
        await page.GotoAsync($"{BaseUrl}/checkout");
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Place order" })).ToBeVisibleAsync();
        await ExpectNoViolationsAsync(page);

        await page.TypeWithKeyboardAsync("input[formcontrolname=addressLine]", "12 Lake Road");
        await page.TypeWithKeyboardAsync("input[formcontrolname=city]", "Chennai");
        await page.TypeWithKeyboardAsync("input[formcontrolname=pincode]", "600002");
        await page.TypeWithKeyboardAsync("input[formcontrolname=phone]", "9876543210");
        await page.PressWithKeyboardAsync("Place order");

        await Expect(page.GetByText("Prices have changed.")).ToBeVisibleAsync();
        await ExpectNoViolationsAsync(page);
    }

    [Fact]
    public async Task Checkout_with_missing_details_has_no_violations()
    {
        var page = await OpenAsCustomerAsync();
        await page.RouteAsync(Basket, route => AnswerAsync(route, 200, BasketOf("filled")));
        await page.GotoAsync($"{BaseUrl}/checkout");

        await page.GetByRole(AriaRole.Button, new() { Name = "Place order" }).ClickAsync();
        await Expect(page.GetByText("Enter the 6 digits of the PIN code.")).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    [Theory]
    [InlineData("orders", 1, "Page 1 of 1")]
    [InlineData("orders", 0, "You have not ordered anything yet.")]
    [InlineData("orders?page=9", 9, "There are no orders on this page.")]
    public async Task The_order_list_and_its_states_have_no_violations(string path, int number, string expected)
    {
        var page = await OpenAsCustomerAsync();
        await FakeOrdersAsync(page, OrderList(number));
        await page.GotoAsync($"{BaseUrl}/{path}");
        await Expect(page.GetByText(expected)).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    [Theory]
    [InlineData("PendingPayment", null, "Waiting for payment")]
    [InlineData("AwaitingRestaurant", null, "Waiting for restaurant")]
    [InlineData("Cancelled", "PaymentDeclined", "Your payment was declined.")]
    [InlineData("Cancelled", "PaymentTimedOut", "Any money held for this order is being released.")]
    [InlineData("Capturing", null, "Accepted, taking payment")]
    [InlineData("Preparing", null, "Being prepared")]
    [InlineData("Ready", null, "Ready")]
    [InlineData("Cancelled", "RestaurantRejected", "The restaurant could not take your order.")]
    [InlineData("Cancelled", "PaymentCaptureFailed", "We could not take your payment.")]
    public async Task An_order_in_each_state_has_no_violations(string status, string? reason, string expected)
    {
        var page = await OpenAsCustomerAsync();
        await FakeOrdersAsync(page, Order(status, reason));
        await page.GotoAsync($"{BaseUrl}/{OrderPath}");
        await Expect(page.GetByText(expected, new() { Exact = true })).ToBeVisibleAsync();

        await ExpectNoViolationsAsync(page);
    }

    private async Task<IPage> OpenAsCustomerAsync()
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await FakeSessionAsync(page, signedIn: true);
        return page;
    }

    private static Task FakeOrdersAsync(IPage page, object answer) =>
        page.RouteAsync(Orders, route => AnswerAsync(route, 200, answer));

    private static Task RefuseAsync(IRoute route, string code, params object[] items) =>
        route.FulfillAsync(new() { Status = 409, Json = new { title = "Refused", status = 409, code, items } });

    private static object BasketOf(string state) => new
    {
        restaurantId = state == "empty" ? null : "a1",
        restaurantName = state == "empty" ? null : "Dosa Corner",
        isOpen = state == "filled",
        items = state == "empty"
            ? []
            : new[]
            {
                new
                {
                    itemId = "i1",
                    name = "Family Thali",
                    price = 1250,
                    quantity = 2,
                    lineTotal = 2500,
                    status = state == "problems" ? "unavailable" : "available",
                },
            },
        total = state == "empty" ? 0 : 2500,
        deliveryDetails = (object?)null,
    };

    // Page 1 holds the only order there is, page 9 is past the end, and 0 stands for no orders at all.
    private static object OrderList(int number) => new
    {
        items = number == 1
            ? new[]
            {
                new
                {
                    id = "o1",
                    restaurantName = "Dosa Corner",
                    total = 2500,
                    placedAt = "2026-12-20T10:00:00Z",
                    status = "AwaitingRestaurant",
                },
            }
            : [],
        page = Math.Max(number, 1),
        pageSize = 20,
        totalCount = number == 0 ? 0 : 1,
    };

    private static object Order(string status, string? reason) => new
    {
        id = "o1",
        restaurantName = "Dosa Corner",
        total = 2500,
        placedAt = "2026-12-20T10:00:00Z",
        status,
        items = new[] { new { name = "Family Thali", unitPrice = 1250, quantity = 2 } },
        delivery = new { addressLine = "12 Lake Road", city = "Chennai", pincode = "600002", phone = "9876543210" },
        cancellationReason = reason,
        paymentReleased = false,
    };
}
