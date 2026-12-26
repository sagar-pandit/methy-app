using Methi.Services.Catalog.Data;
using Methi.Services.Catalog.Editing;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Methi.Services.Catalog.IntegrationTests;

public class EditorTests(CatalogFixture catalog)
{
    [Fact]
    public async Task Nothing_may_be_edited_until_the_caller_is_known()
    {
        var restaurant = new Guid("10000000-0000-0000-0000-000000000001");
        await using var scope = catalog.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        using var logs = new RecordedLogs();
        using var factory = LoggerFactory.Create(builder => builder.AddProvider(logs));
        var nobody = new Editor(factory.CreateLogger<Editor>());
        var staff = new Editor(factory.CreateLogger<Editor>());
        staff.ActAsStaff("meera", restaurant);
        var administrator = new Editor(factory.CreateLogger<Editor>());
        administrator.ActAsAdministrator("asha");

        Assert.Equal(0, await CountAsync(nobody));
        Assert.Throws<InvalidOperationException>(() => nobody.RestaurantId);
        Assert.Equal(1, await CountAsync(staff));
        Assert.True(await CountAsync(administrator) > 50);

        Task<int> CountAsync(Editor editor) =>
            editor.Restaurants(database).CountAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public void A_change_is_logged_with_the_account_that_made_it()
    {
        using var logs = new RecordedLogs();
        using var factory = LoggerFactory.Create(builder => builder.AddProvider(logs));
        var editor = new Editor(factory.CreateLogger<Editor>());
        editor.ActAsStaff("meera", Guid.NewGuid());
        var dish = Guid.NewGuid();

        editor.Record("dish-changed", dish);

        var entry = Assert.Single(logs.Entries);
        Assert.Equal("dish-changed", entry.Values["Change"]);
        Assert.Equal(dish, entry.Values["Id"]);
        Assert.Equal("staff", entry.Values["Role"]);
        Assert.Equal("meera", entry.Values["UserId"]);
    }
}
