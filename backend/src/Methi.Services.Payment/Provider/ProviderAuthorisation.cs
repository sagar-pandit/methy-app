namespace Methi.Services.Payment.Provider;

public enum ProviderStatus
{
    Approved,
    Declined,
    Voided,
    Captured,

    /// <summary>The held money cannot be taken. It stays held until released.</summary>
    CaptureRefused,
}

/// <summary>The mock provider's own memory of what it was asked to do.</summary>
public class ProviderAuthorisation
{
    public Guid IdempotencyKey { get; init; }
    public decimal Amount { get; init; }
    public ProviderStatus Status { get; set; }
}
