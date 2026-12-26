using Methi.Messaging.Contracts;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.IntegrationTests;

public class StaffCopyTests(ContainerStack stack)
{
    private static readonly Guid Restaurant = Guid.NewGuid();

    [Fact]
    public async Task Older_news_does_not_restore_access_and_the_same_version_repairs()
    {
        await using var app = await OrderingApp.StartAsync(stack);
        await app.PublishAsync(new StaffChanged("vikram", Restaurant, 1, true));
        await app.PublishAsync(new StaffChanged("vikram", Restaurant, 2, false));
        await app.PublishAsync(new StaffChanged("vikram", Restaurant, 1, true));
        // Handled one at a time and in order, so this one arrives after the others.
        await app.PublishAsync(new StaffChanged("later", Restaurant, 1, true));
        await WaitForAsync(app, "later", active: true);

        await WaitForAsync(app, "vikram", active: false);

        await app.PublishAsync(new StaffChanged("vikram", Restaurant, 2, true));
        await WaitForAsync(app, "vikram", active: true);
    }

    private static Task WaitForAsync(OrderingApp app, string userId, bool active) => ContainerStack.EventuallyAsync(
        async () => await app.QueryAsync(async database =>
            (await database.Staff.SingleOrDefaultAsync(staff => staff.UserId == userId))?.IsActive == active),
        $"{userId} is active: {active}");
}
