using Methi.Services.Ordering.Data;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Methi.Services.Ordering.IntegrationTests;

/// <summary>Orders that a restaurant already had are still in its queue after the upgrade.</summary>
public class OrderMigrationTests(ContainerStack stack)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Orders_that_reached_their_restaurant_are_marked()
    {
        var options = new DbContextOptionsBuilder<OrderingDbContext>().UseSqlServer(stack.NewDatabase()).Options;
        await using var database = new OrderingDbContext(options);
        var migrator = database.GetService<IMigrator>();
        await ContainerStack.CreateDatabaseAsync(() => migrator.MigrateAsync("AddCityAliases", Cancel));
        await database.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO Orders (Id, CustomerId, RestaurantId, RestaurantName, Status, CancellationReason, Total,
                AddressLine, City, Pincode, Phone, PlacedAt, IdempotencyKey, RequestHash)
            SELECT NEWID(), 'asha', NEWID(), name, status, reason, 1, 'a', 'Pune', '411001', '9876543210',
                '2026-12-20T10:00:00+00:00', NEWID(), ''
            FROM (VALUES ('waiting', 'AwaitingRestaurant', NULL),
                ('unanswered', 'Cancelled', 'RestaurantDidNotRespond'),
                ('declined', 'Cancelled', 'PaymentDeclined'),
                ('unpaid', 'PendingPayment', NULL)) AS old(name, status, reason)
            """,
            Cancel);

        await migrator.MigrateAsync(cancellationToken: Cancel);

        var reached = await database.Orders
            .Where(order => order.ReachedRestaurantAt != null)
            .Select(order => order.RestaurantName)
            .ToListAsync(Cancel);
        Assert.Equal(["unanswered", "waiting"], reached.Order());
    }
}
