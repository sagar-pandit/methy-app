namespace Methi.Services.Ordering.Orders;

/// <summary>The <c>Ordering</c> section of the settings.</summary>
public class OrderingOptions
{
    public const string Section = "Ordering";

    /// <summary>How long a payment may take.</summary>
    public TimeSpan PaymentTimeLimit { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>How long the restaurant may take to respond.</summary>
    public TimeSpan RestaurantTimeLimit { get; set; } = TimeSpan.FromMinutes(8);

    /// <summary>How long taking the money may take before an administrator is alerted.</summary>
    public TimeSpan CaptureTimeLimit { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>How often the worker looks for orders whose time is up.</summary>
    public TimeSpan Poll { get; set; } = TimeSpan.FromSeconds(1);
}
