namespace Methi.Messaging.Contracts;

/// <summary>Whether a person works at a restaurant, as it is now. The name is not sent.</summary>
public sealed record StaffChanged(string UserId, Guid RestaurantId, int Version, bool IsActive) : IMessage
{
    public const int UserIdMaxLength = 100;

    public static MessageRoute Route => new(MessageRoute.Events, "staff.changed");

    public IEnumerable<string> Problems() =>
    [
        .. Rules.Text(UserId, UserIdMaxLength, nameof(UserId)),
        .. Rules.Id(RestaurantId, nameof(RestaurantId)),
        .. Rules.Version(Version),
    ];
}
