using Methy.Messaging;
using Methy.Messaging.Contracts;
using Methy.Messaging.Rabbit;
using Methy.Services.Payment.Data;
using Methy.Services.Payment.Provider;

namespace Methy.Services.Payment.Payments;

/// <summary>Everything Payment does: the two commands, the worker and the provider it calls.</summary>
public static class PaymentSetup
{
    public static void AddPayments(this IHostApplicationBuilder builder)
    {
        builder.Services.Configure<PaymentOptions>(builder.Configuration.GetSection(PaymentOptions.Section));
        builder.Services.AddSingleton<IPaymentProvider, MockPaymentProvider>();
        builder.Services.AddSingleton<PaymentProcessor>();
        builder.Services.AddHostedService<PaymentWorker>();
        builder.AddMethyMessaging<PaymentDbContext>()
            .Consume(Topology.Payment)
            .Handle<AuthorisePayment, AuthorisePaymentHandler>()
            .Handle<VoidPayment, VoidPaymentHandler>();
    }
}
