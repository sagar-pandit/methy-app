using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;

namespace Methi.Saga.IntegrationTests;

/// <summary>What is managed in Catalog decides what can be ordered.</summary>
public class NewRestaurantTests(ContainerStack stack)
{
    private const string Admin = "/api/v1/admin";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_restaurant_added_by_an_administrator_takes_an_order_and_finishes_it_after_closing()
    {
        await using var shop = await Shop.CreateAsync(stack);
        shop.StartOrdering();
        shop.StartPayment();
        using var admin = await shop.StartCatalogAsync(stack);
        var (restaurant, dish) = await OpenRestaurantAsync(shop, admin);
        using var linked = await admin.PostAsJsonAsync(
            $"{Admin}/restaurants/{restaurant}/staff", new { userId = Shop.Staff, name = "Vikram" }, Cancel);
        await ContainerStack.EventuallyAsync(
            () => shop.OrderingAsync(database => database.Staff.AnyAsync()), "the staff link is copied");

        var order = await PlacedAsync(await shop.CheckOutAsync(restaurant, dish, 200m));
        await shop.WaitForOrderAsync(order, "AwaitingRestaurant");
        await ChangeAsync(admin, $"menu-items/{dish}", new { name = "Renamed", price = 300 });
        await ChangeAsync(admin, $"restaurants/{restaurant}", new { name = "Renamed", isActive = false });
        await ContainerStack.EventuallyAsync(
            () => shop.OrderingAsync(database => database.Restaurants.AnyAsync(row => !row.IsActive)),
            "the restaurant is closed");

        // The order keeps what it was placed with, and can be finished.
        var placed = await shop.OrderingAsync(database =>
            database.Orders.Include(row => row.Lines).SingleAsync(row => row.Id == order, Cancel));
        Assert.Equal("New Kitchen", placed.RestaurantName);
        Assert.Equal(("Thali", 200m), (Assert.Single(placed.Lines).Name, placed.Lines[0].UnitPrice));
        Assert.Equal(HttpStatusCode.OK, await shop.AnswerAsync(order, "accept"));
        await shop.WaitForOrderAsync(order, "Preparing");
        Assert.Equal(HttpStatusCode.OK, await shop.AnswerAsync(order, "ready"));
    }

    [Fact]
    public async Task A_change_made_while_Ordering_is_stopped_applies_when_it_is_back()
    {
        await using var shop = await Shop.CreateAsync(stack);
        shop.StartOrdering();
        shop.StartPayment();
        using var admin = await shop.StartCatalogAsync(stack);
        var (restaurant, dish) = await OpenRestaurantAsync(shop, admin);

        await shop.StopOrderingAsync();
        await ChangeAsync(admin, $"menu-items/{dish}", new { price = 250 });
        shop.StartOrdering();
        await ContainerStack.EventuallyAsync(
            () => shop.OrderingAsync(database => database.MenuItems.AnyAsync(row => row.Price == 250m)),
            "the new price is copied");

        using var oldPrice = await shop.CheckOutAsync(restaurant, dish, 200m);
        Assert.False(oldPrice.IsSuccessStatusCode);
        await PlacedAsync(await shop.CheckOutAsync(restaurant, dish, 250m));
    }

    /// <summary>From an empty Catalog to a restaurant that Ordering knows, with requests alone.</summary>
    private static async Task<(Guid Restaurant, Guid Dish)> OpenRestaurantAsync(Shop shop, HttpClient admin)
    {
        var city = await AddAsync(admin, "cities", new { name = "Pune" });
        var restaurant = await AddAsync(admin, "restaurants", new
        {
            name = "New Kitchen",
            cuisine = "Maharashtrian",
            addressLine = "4 FC Road",
            pincode = "411004",
            cityId = city,
        });
        var section = await AddAsync(admin, $"restaurants/{restaurant}/menu-sections", new { name = "Mains" });
        var dish = await AddAsync(
            admin, $"menu-sections/{section}/items", new { name = "Thali", price = 200, isVegetarian = true });
        var periods = new[] { new { day = "Wednesday", opensAt = "09:00:00", closesAt = "22:00:00" } };
        using var hours = await admin.PutAsJsonAsync(
            $"{Admin}/restaurants/{restaurant}/opening-hours", new { periods }, Cancel);
        Assert.Equal(HttpStatusCode.NoContent, hours.StatusCode);
        await ChangeAsync(admin, $"restaurants/{restaurant}", new { isActive = true });
        await ContainerStack.EventuallyAsync(
            () => shop.OrderingAsync(async database =>
                await database.MenuItems.AnyAsync() && await database.Restaurants.AnyAsync(row => row.IsActive)),
            "the new restaurant is copied");
        return (restaurant, dish);
    }

    private static async Task<Guid> AddAsync(HttpClient admin, string path, object body)
    {
        using var response = await admin.PostAsJsonAsync($"{Admin}/{path}", body, Cancel);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
    }

    private static async Task ChangeAsync(HttpClient admin, string path, object change)
    {
        using var response = await admin.PatchAsJsonAsync($"{Admin}/{path}", change, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<Guid> PlacedAsync(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<Shop.Accepted>(Cancel))!.Id;
        }
    }
}
