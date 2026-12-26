using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Services.Payment.Data;
using Methi.Services.Payment.Provider;
using Prometheus;

namespace Methi.Services.Payment.Payments;

/// <summary>Records what became of a payment and queues the news for Ordering.</summary>
public static class PaymentOutcomes
{
    private static readonly Counter Results = Metrics.CreateCounter(
        "methi_payments_total", "Payments by what became of them.", "result");

    /// <summary>The provider's answer to "hold this money".</summary>
    public static void Apply(
        this PaymentDbContext database, Payment payment, ProviderStatus answer, DateTimeOffset now)
    {
        switch (answer)
        {
            case ProviderStatus.Approved:
                payment.Authorise(now);
                Count("authorised");
                // Nobody waits for a cancelled order's money, which the worker releases next.
                if (!payment.VoidRequested)
                {
                    database.AddToOutbox(new PaymentAuthorised(payment.OrderId));
                }

                break;
            case ProviderStatus.Declined:
                payment.Decline();
                Count("declined");
                database.AddToOutbox(new PaymentDeclined(payment.OrderId));
                database.ConfirmNothingHeld(payment);
                break;
            case ProviderStatus.Voided:
                database.Released(payment);
                break;
            default:
                throw new InvalidOperationException($"{answer} is not an answer to holding money.");
        }
    }

    /// <summary>The provider's answer to "take the held money".</summary>
    public static void ApplyCapture(
        this PaymentDbContext database, Payment payment, ProviderStatus answer, DateTimeOffset now)
    {
        if (answer == ProviderStatus.Captured)
        {
            payment.Capture();
            Count("captured");
            database.AddToOutbox(new PaymentCaptured(payment.OrderId));
        }
        else
        {
            payment.RefuseCapture(now);
            Count("capture-refused");
            database.AddToOutbox(new CaptureFailed(payment.OrderId));
        }
    }

    public static void Released(this PaymentDbContext database, Payment payment)
    {
        payment.Voided();
        Count("released");
        database.AddToOutbox(new PaymentVoided(payment.OrderId));
    }

    public static void NotCharged(this PaymentDbContext database, Payment payment)
    {
        payment.NothingCharged();
        Count("not-charged");
        database.ConfirmNothingHeld(payment);
    }

    /// <summary>Answers a request to release money when there is none to release.</summary>
    public static void ConfirmNothingHeld(this PaymentDbContext database, Payment payment)
    {
        if (payment.VoidRequested)
        {
            database.AddToOutbox(new PaymentVoided(payment.OrderId));
        }
    }

    public static void CountReleaseFailure() => Count("release-failed");

    private static void Count(string result) => Results.WithLabels(result).Inc();
}
