using System.Text.Json;
using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Publishing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Methi.Services.Catalog.IntegrationTests;

public class RepublishTests(CatalogFixture catalog)
{
    [Fact]
    public async Task Every_restaurant_and_item_is_queued_and_inactive_ones_are_included()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scope = catalog.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        var restaurants = await database.Restaurants.CountAsync(cancellationToken);
        var items = await database.Restaurants
            .SelectMany(restaurant => restaurant.MenuSections)
            .SelectMany(section => section.Items)
            .CountAsync(cancellationToken);
        var before = await database.Set<OutboxMessage>()
            .MaxAsync(row => (long?)row.Sequence, cancellationToken) ?? 0;

        await database.RepublishAsync(cancellationToken);

        var rows = await database.Set<OutboxMessage>()
            .AsNoTracking()
            .Where(row => row.Sequence > before)
            .ToListAsync(cancellationToken);
        var changed = Read<RestaurantChanged>(rows);
        var menus = Read<MenuChanged>(rows);
        Assert.Equal(restaurants, changed.Count);
        Assert.Contains(changed, restaurant => !restaurant.IsActive);
        Assert.Equal(items, menus.Sum(menu => menu.Items.Count));
        Assert.Contains(menus.SelectMany(menu => menu.Items), item => !item.IsActive);
        Assert.All(changed, restaurant => Assert.Empty(restaurant.Problems()));
        Assert.All(
            changed.Where(restaurant => restaurant.City == "Mumbai"),
            restaurant => Assert.Equal(["Bombay"], restaurant.CityAliases!));
        Assert.All(menus, menu => Assert.Empty(menu.Problems()));
        var staff = Read<StaffChanged>(rows);
        Assert.Equal(await database.Staff.CountAsync(cancellationToken), staff.Count);
        Assert.All(staff, person => Assert.Empty(person.Problems()));
    }

    private static List<TMessage> Read<TMessage>(IEnumerable<OutboxMessage> rows)
        where TMessage : IMessage =>
        [.. rows
            .Where(row => row.Type == typeof(TMessage).Name)
            .Select(row => JsonSerializer.Deserialize<TMessage>(row.Payload, MessageJson.Options)!)];
}
