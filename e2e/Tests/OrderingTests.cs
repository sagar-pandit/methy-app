using System.Diagnostics;
using System.Text.Json;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Methi.E2E.Tests;

/// <summary>
/// Placing and paying for an order (spec 004, Stories 1 to 4). Needs the local stack with its sample
/// data: docker compose up. See <see cref="LocalStack"/>. The 5 and 8 minute time limits are tested
/// against the services, where the clock can be moved.
/// </summary>
public class OrderingTests : IAsyncLifetime
{
    private const string Gateway = LocalStack.Gateway;
    private const string Customer = "customer@methi.local";
    private const string Admin = "admin@methi.local";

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

    private record Dish(string Id, string Name, decimal Price);

    private record Kitchen(string Id, string City, string Pincode, Dish First, Dish Second);

    [Fact]
    public async Task A_basket_can_be_changed_and_is_there_in_another_browser()
    {
        var page = await SignInWithAnEmptyBasketAsync();
        var kitchen = await FindOpenKitchenAsync(page);

        await AddAsync(page, kitchen, kitchen.First);
        await AddAsync(page, kitchen, kitchen.Second);
        await page.GotoAsync($"{Gateway}/basket");
        await PressAsync(page, $"One more {kitchen.First.Name}");
        await Expect(page.GetByText("Quantity 2")).ToBeVisibleAsync();
        await PressAsync(page, $"Remove {kitchen.Second.Name}");
        await Expect(page.GetByText(kitchen.Second.Name)).ToBeHiddenAsync();

        var elsewhere = await SignInAsync(Customer);
        await elsewhere.GotoAsync($"{Gateway}/basket");
        await Expect(elsewhere.GetByText("Quantity 2")).ToBeVisibleAsync();
        await Expect(elsewhere.GetByText(kitchen.First.Name)).ToBeVisibleAsync();
    }

    [Fact]
    public async Task An_approved_order_waits_for_the_restaurant_within_5_seconds()
    {
        var page = await SignInWithAnEmptyBasketAsync();
        var kitchen = await FindOpenKitchenAsync(page);
        await AddAsync(page, kitchen, kitchen.First);
        await FillCheckoutAsync(page, kitchen);

        var clock = Stopwatch.StartNew();
        await PressAsync(page, "Place order");
        await Expect(page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Waiting for restaurant" }))
            .ToBeVisibleAsync(new() { Timeout = 5_000 });
        TestContext.Current.TestOutputHelper?.WriteLine($"Waiting for restaurant after {clock.Elapsed}.");
        var order = page.Url;

        var basket = await page.CallAsync("GET", "/api/v1/basket");
        Assert.Equal(0, basket.Body.GetProperty("items").GetArrayLength());
        await page.GotoAsync($"{Gateway}/orders");
        var newest = page.GetByRole(AriaRole.Navigation, new() { Name = "Your orders" })
            .GetByRole(AriaRole.Link).First;
        await Expect(newest).ToContainTextAsync("Waiting for restaurant");
        await newest.ClickAsync();
        await Expect(page).ToHaveURLAsync(order);
        await Expect(page.GetByText($"12 Lake Road, {kitchen.City} {kitchen.Pincode}")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_changed_price_is_enforced_within_10_seconds()
    {
        var page = await SignInWithAnEmptyBasketAsync();
        var kitchen = await FindOpenKitchenAsync(page);
        var dish = kitchen.First;
        var admin = await SignInAsync(Admin);
        await AddAsync(page, kitchen, dish);
        await FillCheckoutAsync(page, kitchen);
        try
        {
            var clock = Stopwatch.StartNew();
            await ChangePriceAsync(admin, dish.Id, dish.Price + 10);
            await WaitForBasketPriceAsync(page, dish.Price + 10);
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"The price took {clock.Elapsed}.");

            // The page still shows the old price, so the order is refused and the new one shown.
            await PressAsync(page, "Place order");
            await Expect(page.GetByText("Prices have changed.")).ToBeVisibleAsync();
            await Expect(page.GetByRole(AriaRole.Alert).GetByRole(AriaRole.Listitem))
                .ToContainTextAsync(dish.Name);
            await PressAsync(page, "Place order");
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Order from" })).ToBeVisibleAsync();
        }
        finally
        {
            await ChangePriceAsync(admin, dish.Id, dish.Price);
        }
    }

    [Fact]
    public async Task A_checkout_sent_twice_gives_one_order_and_only_an_administrator_changes_prices()
    {
        var page = await SignInWithAnEmptyBasketAsync();
        var kitchen = await FindOpenKitchenAsync(page);
        var dish = kitchen.First;
        await AddAsync(page, kitchen, dish);
        var checkout = new
        {
            restaurantId = kitchen.Id,
            items = new[] { new { itemId = dish.Id, quantity = 1, price = dish.Price } },
            delivery = new { addressLine = "12 Lake Road", city = kitchen.City, pincode = kitchen.Pincode, phone = "9876543210" },
            paymentToken = "tok_approve",
        };
        var key = Guid.NewGuid().ToString();

        var answers = await Task.WhenAll(
            page.CallAsync("POST", "/api/v1/orders", checkout, key),
            page.CallAsync("POST", "/api/v1/orders", checkout, key));
        var refused = await page.CallAsync("PATCH", $"/api/v1/admin/menu-items/{dish.Id}", new { price = 1 });

        var ids = answers.Select(answer => answer.Body.GetProperty("id").GetString()).ToList();
        Assert.Equal(ids[0], ids[1]);
        Assert.Equal(403, refused.Status);
    }

    [Fact]
    public async Task A_declined_payment_cancels_the_order_and_keeps_the_items()
    {
        var page = await SignInWithAnEmptyBasketAsync();
        var kitchen = await FindOpenKitchenAsync(page);
        await AddAsync(page, kitchen, kitchen.First);
        await FillCheckoutAsync(page, kitchen);
        await page.GetByRole(AriaRole.Radio, new() { Name = "Declines" }).CheckAsync();

        await PressAsync(page, "Place order");

        await Expect(page.GetByText("Your payment was declined.")).ToBeVisibleAsync(new() { Timeout = 10_000 });
        await page.GotoAsync($"{Gateway}/basket");
        await Expect(page.GetByText(kitchen.First.Name)).ToBeVisibleAsync();
    }

    private async Task<IPage> SignInAsync(string email)
    {
        var page = await LocalStack.OpenPageAsync(_browser);
        await page.GotoAsync($"{Gateway}/restaurants");
        await LocalStack.SignInFromTheHeaderAsync(page, email);
        return page;
    }

    // Every test signs in as the same customer, whose basket is kept between them.
    private async Task<IPage> SignInWithAnEmptyBasketAsync()
    {
        var page = await SignInAsync(Customer);
        var basket = await page.CallAsync("GET", "/api/v1/basket");
        foreach (var item in basket.Body.GetProperty("items").EnumerateArray())
        {
            var id = item.GetProperty("itemId").GetString();
            var removed = await page.CallAsync("DELETE", $"/api/v1/basket/items/{id}");
            Assert.Equal(200, removed.Status);
        }

        return page;
    }

    // Which restaurants are open depends on the time of day, so one is looked for.
    private static async Task<Kitchen> FindOpenKitchenAsync(IPage page)
    {
        for (var number = 1; number <= 3; number++)
        {
            var list = await page.CallAsync("GET", $"/api/v1/restaurants?page={number}");
            foreach (var restaurant in list.Body.GetProperty("items").EnumerateArray())
            {
                if (!restaurant.GetProperty("isOpen").GetBoolean())
                {
                    continue;
                }

                var id = restaurant.GetProperty("id").GetString()!;
                var details = (await page.CallAsync("GET", $"/api/v1/restaurants/{id}")).Body;
                var dishes = ReadDishes(details);
                if (dishes.Count >= 2)
                {
                    // Delivery is only within the restaurant's own city.
                    var address = details.GetProperty("address");
                    return new Kitchen(
                        id,
                        address.GetProperty("city").GetString()!,
                        address.GetProperty("pincode").GetString()!,
                        dishes[0],
                        dishes[1]);
                }
            }
        }

        throw new InvalidOperationException("No restaurant with two available dishes is open now.");
    }

    private static List<Dish> ReadDishes(JsonElement restaurant) =>
        restaurant.GetProperty("menuSections").EnumerateArray()
            .SelectMany(section => section.GetProperty("items").EnumerateArray())
            .Where(item => item.GetProperty("isAvailable").GetBoolean())
            .Select(item => new Dish(
                item.GetProperty("id").GetString()!,
                item.GetProperty("name").GetString()!,
                item.GetProperty("price").GetDecimal()))
            .ToList();

    private static async Task AddAsync(IPage page, Kitchen kitchen, Dish dish)
    {
        await page.GotoAsync($"{Gateway}/restaurants/{kitchen.Id}");
        await PressAsync(page, $"Add to basket: {dish.Name}");
        await Expect(page.GetByText("In your basket: 1")).ToBeVisibleAsync();
    }

    private static async Task FillCheckoutAsync(IPage page, Kitchen kitchen)
    {
        await page.GotoAsync($"{Gateway}/checkout");
        await page.GetByLabel("Address").FillAsync("12 Lake Road");
        await page.GetByLabel("City").FillAsync(kitchen.City);
        await page.GetByLabel("PIN code").FillAsync(kitchen.Pincode);
        await page.GetByLabel("Mobile number").FillAsync("9876543210");
    }

    private static async Task ChangePriceAsync(IPage admin, string itemId, decimal price)
    {
        var answer = await admin.CallAsync("PATCH", $"/api/v1/admin/menu-items/{itemId}", new { price });
        Assert.Equal(200, answer.Status);
    }

    // The basket is priced from Ordering's own copy of the menu, so this waits for the copy.
    private static async Task WaitForBasketPriceAsync(IPage page, decimal price)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(30))
        {
            var basket = await page.CallAsync("GET", "/api/v1/basket");
            JsonElement item = basket.Body.GetProperty("items")[0];
            if (item.GetProperty("price").GetDecimal() == price)
            {
                return;
            }

            await Task.Delay(200);
        }

        Assert.Fail($"Ordering never saw the price {price}.");
    }

    private static Task PressAsync(IPage page, string button) =>
        page.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }).ClickAsync();
}
