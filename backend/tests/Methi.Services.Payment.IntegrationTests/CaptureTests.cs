using Methi.Messaging.Contracts;
using Methi.Services.Payment.Payments;
using Methi.Services.Payment.Provider;
using Methi.Tests;
using Microsoft.Extensions.DependencyInjection;

namespace Methi.Services.Payment.IntegrationTests;

public class CaptureTests(ContainerStack stack)
{
    private static readonly TimeSpan AMinute = TimeSpan.FromMinutes(1);
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Held_money_is_taken_once_also_long_after_the_time_limit_for_holding_it()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = await HeldAsync(app, MockPaymentProvider.Approves);
        app.Clock.Advance(TimeSpan.FromMinutes(20));

        await app.PublishAsync(new CapturePayment(order));
        await app.WaitForStatusAsync(order, PaymentStatus.Captured);
        await app.PublishAsync(new CapturePayment(order));
        await ContainerStack.EventuallyAsync(
            async () => (await app.PublishedAsync(order)).Count == 3, "the capture is reported again");

        Assert.Equal(
            [nameof(PaymentAuthorised), nameof(PaymentCaptured), nameof(PaymentCaptured)],
            await app.PublishedAsync(order));
        Assert.Equal(ProviderStatus.Captured, await ProviderStatusAsync(app, order));
    }

    [Fact]
    public async Task Captured_money_is_never_released()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = await HeldAsync(app, MockPaymentProvider.Approves);
        await app.PublishAsync(new CapturePayment(order));
        await app.WaitForStatusAsync(order, PaymentStatus.Captured);

        await app.PublishAsync(new VoidPayment(order));
        await ContainerStack.EventuallyAsync(
            async () => (await app.FindAsync(order))!.VoidRequested, "the release is noted");
        app.Clock.Advance(AMinute);

        Assert.Equal(ProviderStatus.Captured, await ProviderStatusAsync(app, order));
        Assert.DoesNotContain(nameof(PaymentVoided), await app.PublishedAsync(order));
    }

    [Fact]
    public async Task A_refused_capture_is_reported_and_the_hold_released_when_asked()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = await HeldAsync(app, MockPaymentProvider.CaptureFails);

        await app.PublishAsync(new CapturePayment(order));
        await app.WaitForMessageAsync(order, nameof(CaptureFailed));
        await app.PublishAsync(new VoidPayment(order));

        await app.WaitForStatusAsync(order, PaymentStatus.Voided);
        Assert.Equal(ProviderStatus.Voided, await ProviderStatusAsync(app, order));
    }

    [Fact]
    public async Task A_late_answer_is_found_when_the_provider_is_asked_again()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = await HeldAsync(app, MockPaymentProvider.CaptureAnswersLate);
        await app.PublishAsync(new CapturePayment(order));
        await WaitForNoAnswerAsync(app, order);
        Assert.DoesNotContain(nameof(PaymentCaptured), await app.PublishedAsync(order));

        app.Clock.Advance(AMinute);

        await app.WaitForStatusAsync(order, PaymentStatus.Captured);
        Assert.Single(await app.PublishedAsync(order), name => name == nameof(PaymentCaptured));
    }

    [Fact]
    public async Task A_capture_that_is_never_answered_is_asked_again_and_stays_held()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = await HeldAsync(app, MockPaymentProvider.CaptureNeverAnswers);
        await app.PublishAsync(new CapturePayment(order));
        await WaitForNoAnswerAsync(app, order);

        app.Clock.Advance(AMinute);
        await ContainerStack.EventuallyAsync(
            async () => (await app.FindAsync(order))!.NextAttemptAt > PaymentApp.Now.AddSeconds(90),
            "it is asked again later");

        Assert.Equal(PaymentStatus.Authorised, (await app.FindAsync(order))!.Status);
        Assert.Equal(ProviderStatus.Approved, await ProviderStatusAsync(app, order));
    }

    [Fact]
    public async Task There_is_nothing_to_take_for_an_unknown_order()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = Guid.NewGuid();

        await app.PublishAsync(new CapturePayment(order));

        await app.WaitForMessageAsync(order, nameof(CaptureFailed));
    }

    private static async Task<Guid> HeldAsync(PaymentApp app, string token)
    {
        var order = Guid.NewGuid();
        await app.PublishAsync(new AuthorisePayment(order, 250m, token, PaymentApp.Now.AddMinutes(5)));
        await app.WaitForStatusAsync(order, PaymentStatus.Authorised);
        return order;
    }

    private static Task WaitForNoAnswerAsync(PaymentApp app, Guid order) => ContainerStack.EventuallyAsync(
        async () => (await app.FindAsync(order))?.NextAttemptAt > PaymentApp.Now.AddSeconds(30),
        "the next try is saved");

    private static Task<ProviderStatus?> ProviderStatusAsync(PaymentApp app, Guid order) =>
        app.Services.GetRequiredService<IPaymentProvider>().FindAsync(order, Cancel);
}
