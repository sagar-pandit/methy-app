using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Services.Catalog.Administration;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Restaurants;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Methi.Services.Catalog.IntegrationTests;

/// <summary>Each test changes a restaurant of its own, and puts it back: other tests read the same data.</summary>
public class AdminTests(CatalogFixture catalog)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_price_and_availability_are_saved_and_announced()
    {
        var (restaurant, item) = await AnItemAsync(skip: 0);
        using var client = CreateClient("admin");

        using var response = await client.PatchAsJsonAsync(
            Item(item.Id), new { price = item.Price + 1.5m, isAvailable = false }, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var changed = (await response.Content.ReadFromJsonAsync<ChangedMenuItem>(Cancel))!;
        Assert.Equal(new ChangedMenuItem(item.Id, item.Price + 1.5m, false, item.Version + 1), changed);
        var news = await LastAsync<MenuChanged>();
        Assert.Equal(restaurant, news.RestaurantId);
        Assert.Equal((changed.Price, false, changed.Version), Summary(Assert.Single(news.Items)));

        using var restored = await client.PatchAsJsonAsync(
            Item(item.Id), new { price = item.Price, isAvailable = item.IsAvailable }, Cancel);
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"price":0}""")]
    [InlineData("""{"price":100001}""")]
    [InlineData("""{"price":10.555}""")]
    [InlineData("""{"price":"abc"}""")]
    public async Task A_wrong_change_is_refused(string body)
    {
        var (_, item) = await AnItemAsync(skip: 1);
        using var client = CreateClient("admin");

        using var response = await client.PatchAsync(Item(item.Id), Json(body), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task New_opening_hours_replace_the_week_and_are_announced()
    {
        var (restaurant, _) = await AnItemAsync(skip: 2);
        var before = await HoursAsync(restaurant);
        using var client = CreateClient("admin");

        using var response = await client.PutAsync(Hours(restaurant), Json(
            """{"periods":[{"day":"Friday","opensAt":"18:00:00","closesAt":"02:00:00"}]}"""), Cancel);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var news = await LastAsync<RestaurantChanged>();
        Assert.Equal(
            [new OpeningPeriodData(DayOfWeek.Friday, new TimeOnly(18, 0), new TimeOnly(2, 0))],
            news.OpeningPeriods);
        Assert.Single(await HoursAsync(restaurant));

        using var restored = await client.PutAsJsonAsync(Hours(restaurant), new
        {
            periods = before.Select(period => new
            {
                day = period.Day.ToString(),
                opensAt = period.OpensAt,
                closesAt = period.ClosesAt,
            }),
        }, Cancel);
        Assert.Equal(HttpStatusCode.NoContent, restored.StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"periods":[{"day":"Someday","opensAt":"10:00:00","closesAt":"11:00:00"}]}""")]
    [InlineData("""{"periods":[{"day":"Friday","closesAt":"11:00:00"}]}""")]
    [InlineData("""{"periods":[{"day":"Friday","opensAt":"25:00:00","closesAt":"11:00:00"}]}""")]
    public async Task Wrong_opening_hours_are_refused(string body)
    {
        var (restaurant, _) = await AnItemAsync(skip: 3);
        using var client = CreateClient("admin");

        using var response = await client.PutAsync(Hours(restaurant), Json(body), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Everything_can_be_republished()
    {
        using var client = CreateClient("admin");

        using var response = await client.PostAsync("/api/v1/admin/catalog/republish", null, Cancel);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<Republished>(Cancel))!.Restaurants > 50);
    }

    [Fact]
    public async Task Something_unknown_is_not_found()
    {
        using var client = CreateClient("admin");

        using var item = await client.PatchAsJsonAsync(Item(Guid.NewGuid()), new { price = 10 }, Cancel);
        using var restaurant = await client.PutAsync(Hours(Guid.NewGuid()), Json("""{"periods":[]}"""), Cancel);

        Assert.Equal(HttpStatusCode.NotFound, item.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, restaurant.StatusCode);
    }

    [Theory]
    [InlineData("customer", HttpStatusCode.Forbidden)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Only_administrators_may_change_anything(string? role, HttpStatusCode expected)
    {
        using var client = CreateClient(role);

        using var response = await client.PostAsync("/api/v1/admin/catalog/republish", null, Cancel);

        Assert.Equal(expected, response.StatusCode);
    }

    /// <summary>The answer as it was before dishes had more to change.</summary>
    private sealed record ChangedMenuItem(Guid Id, decimal Price, bool IsAvailable, int Version);

    private HttpClient CreateClient(string? role)
    {
        var client = catalog.CreateClient();
        if (role is not null)
        {
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", TestTokens.Create(roles: [role]));
        }

        return client;
    }

    private static string Item(Guid id) => $"/api/v1/admin/menu-items/{id}";

    private static string Hours(Guid restaurant) => $"/api/v1/admin/restaurants/{restaurant}/opening-hours";

    private static StringContent Json(string body) => new(body, System.Text.Encoding.UTF8, "application/json");

    private static (decimal, bool, int) Summary(MenuItemData item) => (item.Price, item.IsAvailable, item.Version);

    private async Task<T> QueryAsync<T>(Func<CatalogDbContext, Task<T>> query)
    {
        await using var scope = catalog.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
    }

    private Task<(Guid Restaurant, MenuItem Item)> AnItemAsync(int skip) => QueryAsync(async database =>
    {
        var restaurant = await database.Restaurants.AsNoTracking()
            .Include(candidate => candidate.MenuSections).ThenInclude(section => section.Items)
            .Where(candidate => candidate.IsActive
                && candidate.MenuSections.Any(section => section.Items.Any(item => item.IsActive)))
            .OrderByDescending(candidate => candidate.Id)
            .Skip(skip)
            .FirstAsync(Cancel);
        return (restaurant.Id, restaurant.MenuSections.SelectMany(section => section.Items).First(item => item.IsActive));
    });

    private Task<List<OpeningPeriod>> HoursAsync(Guid restaurant) => QueryAsync(database =>
        database.Restaurants.AsNoTracking()
            .Where(candidate => candidate.Id == restaurant)
            .SelectMany(candidate => candidate.OpeningPeriods)
            .ToListAsync(Cancel));

    private Task<TMessage> LastAsync<TMessage>() => QueryAsync(async database =>
    {
        var row = await database.Set<OutboxMessage>().AsNoTracking()
            .Where(candidate => candidate.Type == typeof(TMessage).Name)
            .OrderByDescending(candidate => candidate.Sequence)
            .FirstAsync(Cancel);
        return JsonSerializer.Deserialize<TMessage>(row.Payload, MessageJson.Options)!;
    });
}
