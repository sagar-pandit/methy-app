namespace Methy.Services.Payment.Payments;

/// <summary>The <c>Payment</c> section of the settings.</summary>
public class PaymentOptions
{
    public const string Section = "Payment";

    /// <summary>How long a call to the provider may take.</summary>
    public TimeSpan ProviderTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>How long to wait before asking again after no answer, or a failed release.</summary>
    public TimeSpan RetryAfter { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>How long one copy of the service keeps a payment to itself. Longer than two calls.</summary>
    public TimeSpan Claim { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How often the worker looks for payments that are due.</summary>
    public TimeSpan Poll { get; set; } = TimeSpan.FromSeconds(1);
}
