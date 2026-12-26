using Methi.Messaging.Consuming;
using Methi.Messaging.Contracts;
using Methi.Messaging.Store;
using Methi.Services.Payment.Data;

namespace Methi.Services.Payment.Payments;

/// <summary>
/// Only remembers what was asked. The worker calls the provider, so that a slow provider never holds
/// up the queue.
/// </summary>
public class AuthorisePaymentHandler(PaymentDbContext database, TimeProvider clock)
    : IMessageHandler<AuthorisePayment>
{
    public async Task<HandleResult> HandleAsync(AuthorisePayment message, CancellationToken cancellationToken)
    {
        // A second command for the same order, or one that was cancelled before it arrived.
        if (await database.Payments.FindAsync([message.OrderId], cancellationToken) is null)
        {
            database.Add(Payment.Pending(
                message.OrderId, message.Amount, message.PaymentToken, message.ExpiresAt, clock.GetUtcNow()));
        }

        return HandleResult.Done;
    }
}

public class VoidPaymentHandler(PaymentDbContext database, TimeProvider clock) : IMessageHandler<VoidPayment>
{
    public async Task<HandleResult> HandleAsync(VoidPayment message, CancellationToken cancellationToken)
    {
        var payment = await database.Payments.FindAsync([message.OrderId], cancellationToken);
        if (payment is null)
        {
            // The release overtook the payment: remember it, so that nothing is ever charged.
            payment = database.Add(Payment.Cancelled(message.OrderId)).Entity;
        }
        else
        {
            payment.RequestVoid(clock.GetUtcNow());
        }

        if (payment.HoldsNothing)
        {
            database.AddToOutbox(new PaymentVoided(payment.OrderId));
        }

        return HandleResult.Done;
    }
}

public class CapturePaymentHandler(PaymentDbContext database, TimeProvider clock) : IMessageHandler<CapturePayment>
{
    public async Task<HandleResult> HandleAsync(CapturePayment message, CancellationToken cancellationToken)
    {
        var payment = await database.Payments.FindAsync([message.OrderId], cancellationToken);
        if (payment?.Status == PaymentStatus.Captured)
        {
            database.AddToOutbox(new PaymentCaptured(message.OrderId));
        }
        else if (payment is { Status: PaymentStatus.Authorised, VoidRequested: false, CaptureRefused: false })
        {
            payment.RequestCapture(clock.GetUtcNow());
        }
        else
        {
            // There is no held money that could be taken.
            database.AddToOutbox(new CaptureFailed(message.OrderId));
        }

        return HandleResult.Done;
    }
}
