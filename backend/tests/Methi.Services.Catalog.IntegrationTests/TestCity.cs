using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Editing;
using Methi.Services.Catalog.Restaurants;
using Methi.Services.Catalog.Staffing;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Methi.Services.Catalog.IntegrationTests;

/// <summary>A city with restaurants of its own, removed afterwards, so that tests of the sample data are not affected.</summary>
public sealed class TestCity : IAsyncDisposable
{
    public const string Admin = "/api/v1/admin";
    public const string Own = "/api/v1/staff/restaurant";

    private readonly CatalogFixture _catalog;
    private readonly List<Guid> _cities = [];

    private TestCity(CatalogFixture catalog)
    {
        _catalog = catalog;
        Administrator = CreateClient("the-admin", "admin");
    }

    public Guid Id { get; private set; }

    public HttpClient Administrator { get; }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task<TestCity> CreateAsync(CatalogFixture catalog)
    {
        var city = new TestCity(catalog);
        city.Id = await city.AddCityAsync();
        return city;
    }

    public HttpClient CreateClient(string? userId, params string[] roles)
    {
        var client = _catalog.CreateClient();
        if (userId is not null)
        {
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", TestTokens.Create(subject: userId, roles: roles));
        }

        return client;
    }

    public async Task<Guid> AddCityAsync()
    {
        var city = await PostAsync<Created>($"{Admin}/cities", new { name = $"City {Guid.NewGuid()}" });
        _cities.Add(city.Id);
        return city.Id;
    }

    public object NewRestaurant(string name = "Test Kitchen", string addressLine = "1 Test Road") =>
        new { name, cuisine = "Cafe", addressLine, pincode = "411001", cityId = Id };

    public Task<ManagedRestaurant> AddRestaurantAsync(string name = "Test Kitchen") =>
        PostAsync<ManagedRestaurant>($"{Admin}/restaurants", NewRestaurant(name));

    public Task<ManagedMenuSection> AddSectionAsync(Guid restaurant, string name = "Mains") =>
        PostAsync<ManagedMenuSection>($"{Admin}/restaurants/{restaurant}/menu-sections", new { name });

    public Task<ManagedMenuItem> AddDishAsync(Guid section, string name = "Thali") =>
        PostAsync<ManagedMenuItem>(
            $"{Admin}/menu-sections/{section}/items", new { name, price = 200, isVegetarian = true });

    public async Task SetHoursAsync(Guid restaurant)
    {
        using var response = await Administrator.PutAsync(
            $"{Admin}/restaurants/{restaurant}/opening-hours",
            Json("""{"periods":[{"day":"Wednesday","opensAt":"09:00:00","closesAt":"22:00:00"}]}"""),
            Cancel);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>A restaurant with hours and one dish, as an administrator prepares it.</summary>
    public async Task<Kitchen> PrepareAsync(string name = "Test Kitchen", bool activate = true)
    {
        var restaurant = await AddRestaurantAsync(name);
        var section = await AddSectionAsync(restaurant.Id);
        var dish = await AddDishAsync(section.Id);
        await SetHoursAsync(restaurant.Id);
        if (activate)
        {
            using var response = await ChangeAsync(restaurant.Id, new { isActive = true });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        return new Kitchen(restaurant.Id, section.Id, dish.Id);
    }

    public Task<HttpResponseMessage> ChangeAsync(Guid restaurant, object change) =>
        Administrator.PatchAsJsonAsync($"{Admin}/restaurants/{restaurant}", change, Cancel);

    /// <summary>A signed-in person who is linked to the restaurant.</summary>
    public async Task<(HttpClient Client, string UserId)> HireAsync(Guid restaurant)
    {
        var userId = $"staff-{Guid.NewGuid()}";
        using var response = await Administrator.PostAsJsonAsync(
            $"{Admin}/restaurants/{restaurant}/staff", new { userId, name = "Meera" }, Cancel);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (CreateClient(userId, "restaurant-staff"), userId);
    }

    /// <summary>What a customer sees, or null.</summary>
    public async Task<RestaurantDetails?> BrowseAsync(Guid restaurant)
    {
        using var visitor = _catalog.CreateClient();
        using var response = await visitor.GetAsync($"/api/v1/restaurants/{restaurant}", Cancel);
        return response.StatusCode == HttpStatusCode.NotFound
            ? null
            : await response.Content.ReadFromJsonAsync<RestaurantDetails>(Cancel);
    }

    /// <summary>The messages about one restaurant, oldest first.</summary>
    public async Task<List<TMessage>> PublishedAsync<TMessage>(Guid restaurant)
        where TMessage : IMessage
    {
        var rows = await QueryAsync(database => database.Set<OutboxMessage>().AsNoTracking()
            .Where(row => row.Type == typeof(TMessage).Name && row.Payload.Contains(restaurant.ToString()))
            .OrderBy(row => row.Sequence)
            .ToListAsync(Cancel));
        var messages = rows.ConvertAll(row => JsonSerializer.Deserialize<TMessage>(row.Payload, MessageJson.Options)!);
        Assert.All(messages, message => Assert.Empty(message.Problems()));
        return messages;
    }

    public async Task<T> QueryAsync<T>(Func<CatalogDbContext, Task<T>> query)
    {
        await using var scope = _catalog.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
    }

    public static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    public async ValueTask DisposeAsync()
    {
        Administrator.Dispose();
        await QueryAsync(async database =>
        {
            var restaurants = database.Restaurants.Where(row => _cities.Contains(row.CityId));
            await database.Set<Staff>()
                .Where(row => restaurants.Any(restaurant => restaurant.Id == row.RestaurantId)).ExecuteDeleteAsync();
            await restaurants.ExecuteDeleteAsync();
            return await database.Cities.Where(row => _cities.Contains(row.Id)).ExecuteDeleteAsync();
        });
    }

    private async Task<T> PostAsync<T>(string path, object body)
    {
        using var response = await Administrator.PostAsJsonAsync(path, body, Cancel);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
    }

    private sealed record Created(Guid Id);
}

public sealed record Kitchen(Guid Restaurant, Guid Section, Guid Dish);
