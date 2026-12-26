using Methi.Messaging;
using Methi.Messaging.Contracts;
using Methi.Messaging.Rabbit;
using Methi.Services.Payment.Data;
using Methi.Services.Payment.Provider;

namespace Methi.Services.Payment.Payments;

/// <summary>Everything Payment does: the three commands, the worker and the provider it calls.</summary>
public static class PaymentSetup
{
    public static void AddPayments(this IHostApplicationBuilder builder)
    {
        builder.Services.Configure<PaymentOptions>(builder.Configuration.GetSection(PaymentOptions.Section));
        builder.Services.AddSingleton<IPaymentProvider, MockPaymentProvider>();
        builder.Services.AddSingleton<PaymentProcessor>();
        builder.Services.AddHostedService<PaymentWorker>();
        builder.AddMethiMessaging<PaymentDbContext>()
            .Consume(Topology.Payment)
            .Handle<AuthorisePayment, AuthorisePaymentHandler>()
            .Handle<VoidPayment, VoidPaymentHandler>()
            .Handle<CapturePayment, CapturePaymentHandler>();
    }
}
