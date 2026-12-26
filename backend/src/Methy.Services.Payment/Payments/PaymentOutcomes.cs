using Methy.Messaging.Contracts;
using Methy.Messaging.Store;
using Methy.Services.Payment.Data;
using Methy.Services.Payment.Provider;
using Prometheus;

namespace Methy.Services.Payment.Payments;

/// <summary>Records what became of a payment and queues the news for Ordering.</summary>
public static class PaymentOutcomes
{
    private static readonly Counter Results = Metrics.CreateCounter(
        "methy_payments_total", "Payments by what became of them.", "result");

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
            default:
                database.Released(payment);
                break;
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
