namespace Methi.Services.Payment.Payments;

public enum PaymentStatus
{
    /// <summary>Not yet tried, or tried and not yet answered.</summary>
    Pending,
    Authorised,

    /// <summary>The money is taken.</summary>
    Captured,
    Declined,
    Voided,
    NotCharged,
}

/// <summary>The money for one order.</summary>
public class Payment
{
    public const int MaxVoidAttempts = 10;

    public Guid OrderId { get; init; }
    public decimal Amount { get; init; }

    /// <summary>The provider's payment reference. Never logged.</summary>
    public required string Token { get; init; }

    public PaymentStatus Status { get; private set; }

    /// <summary>Ordering has asked for the money to be released.</summary>
    public bool VoidRequested { get; private set; }

    /// <summary>The provider has been asked at least once, so it may hold the money.</summary>
    public bool Attempted { get; private set; }

    /// <summary>Ordering has asked for the money to be taken.</summary>
    public bool CaptureRequested { get; private set; }

    /// <summary>The provider has been asked to take it at least once, so it may have.</summary>
    public bool CaptureAttempted { get; private set; }

    /// <summary>The provider will not give the money up. Only a release can follow.</summary>
    public bool CaptureRefused { get; private set; }

    public int VoidAttempts { get; private set; }

    /// <summary>Releasing the money kept failing, so a person has to look.</summary>
    public bool NeedsAttention { get; private set; }

    /// <summary>A payment that was not tried by then is never tried.</summary>
    public DateTimeOffset ExpiresAt { get; init; }

    /// <summary>When the worker has something to do next. Empty when there is nothing.</summary>
    public DateTimeOffset? NextAttemptAt { get; private set; }

    public byte[] RowVersion { get; } = [];

    public static Payment Pending(
        Guid orderId, decimal amount, string token, DateTimeOffset expiresAt, DateTimeOffset now) => new()
        {
            OrderId = orderId,
            Amount = amount,
            Token = token,
            ExpiresAt = expiresAt,
            NextAttemptAt = now,
        };

    /// <summary>The release was asked for before the payment arrived: nothing must be charged.</summary>
    public static Payment Cancelled(Guid orderId) => new()
    {
        OrderId = orderId,
        Token = "",
        Status = PaymentStatus.NotCharged,
        VoidRequested = true,
    };

    /// <summary>Whether the provider may still be asked to hold the money.</summary>
    public bool MayBeCharged(DateTimeOffset now) => !VoidRequested && ExpiresAt > now;

    /// <summary>Keeps other copies of the service away while the provider is called.</summary>
    public void Claim(DateTimeOffset until) => NextAttemptAt = until;

    public void MarkAttempted() => Attempted = true;

    public void Authorise(DateTimeOffset now)
    {
        Status = PaymentStatus.Authorised;
        NextAttemptAt = VoidRequested ? now : null;
    }

    public void Decline() => Finish(PaymentStatus.Declined);

    public void NothingCharged() => Finish(PaymentStatus.NotCharged);

    public void Voided() => Finish(PaymentStatus.Voided);

    public void RetryAt(DateTimeOffset when) => NextAttemptAt = when;

    public void RequestCapture(DateTimeOffset now)
    {
        if (Status == PaymentStatus.Authorised && !VoidRequested && !CaptureRefused && !CaptureRequested)
        {
            CaptureRequested = true;
            NextAttemptAt = now;
        }
    }

    public void MarkCaptureAttempted() => CaptureAttempted = true;

    public void Capture() => Finish(PaymentStatus.Captured);

    public void RefuseCapture(DateTimeOffset now)
    {
        CaptureRefused = true;
        NextAttemptAt = VoidRequested ? now : null;
    }

    /// <summary>Whether there is, for certain, no money held.</summary>
    public bool HoldsNothing => Status is PaymentStatus.Declined or PaymentStatus.Voided or PaymentStatus.NotCharged;

    /// <summary>
    /// Held money is released at once. A payment that is still waiting keeps its schedule, because the
    /// provider may be answering at this moment.
    /// </summary>
    public void RequestVoid(DateTimeOffset now)
    {
        VoidRequested = true;
        if (Status == PaymentStatus.Authorised && !NeedsAttention)
        {
            NextAttemptAt = now;
        }
    }

    public void VoidFailed(DateTimeOffset retryAt)
    {
        VoidAttempts++;
        NeedsAttention = VoidAttempts >= MaxVoidAttempts;
        NextAttemptAt = NeedsAttention ? null : retryAt;
    }

    private void Finish(PaymentStatus status)
    {
        Status = status;
        NextAttemptAt = null;
    }
}
