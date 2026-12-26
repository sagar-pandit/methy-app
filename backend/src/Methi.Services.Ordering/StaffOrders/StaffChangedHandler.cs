using Methi.Messaging.Consuming;
using Methi.Messaging.Contracts;
using Methi.Services.Ordering.Data;

namespace Methi.Services.Ordering.StaffOrders;

/// <summary>Takes over Catalog's staff records.</summary>
public class StaffChangedHandler(OrderingDbContext database) : IMessageHandler<StaffChanged>
{
    public async Task<HandleResult> HandleAsync(StaffChanged message, CancellationToken cancellationToken)
    {
        var copy = await database.Staff.FindAsync([message.UserId], cancellationToken);
        if (copy is null)
        {
            copy = database.Add(new StaffCopy { UserId = message.UserId }).Entity;
        }
        else if (message.Version < copy.Version)
        {
            // Older news must not restore access.
            return HandleResult.Done;
        }

        copy.Version = message.Version;
        copy.RestaurantId = message.RestaurantId;
        copy.IsActive = message.IsActive;
        return HandleResult.Done;
    }
}
