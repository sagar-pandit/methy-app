using Methi.Messaging.Contracts;
using Methi.Services.Payment.Data;
using Methi.Services.Payment.Payments;
using Methi.Services.Payment.Provider;
using Methi.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Methi.Services.Payment.IntegrationTests;

public class VoidAndTimeoutTests(ContainerStack stack)
{
    private static readonly TimeSpan AMinute = TimeSpan.FromMinutes(1);

    [Fact]
    public async Task A_late_answer_is_found_when_the_provider_is_asked_again()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = await AskAsync(app, MockPaymentProvider.AnswersLate);
        await WaitForNoAnswerAsync(app, order);
        Assert.Empty(await app.PublishedAsync(order));

        app.Clock.Advance(AMinute);

        await app.WaitForMessageAsync(order, nameof(PaymentAuthorised));
        Assert.Equal(PaymentStatus.Authorised, (await app.FindAsync(order))!.Status);
    }

    [Fact]
    public async Task A_payment_that_is_never_answered_is_given_up_after_its_time_limit()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = await AskAsync(app, MockPaymentProvider.NeverAnswers);
        await WaitForNoAnswerAsync(app, order);

        app.Clock.Advance(TimeSpan.FromMinutes(6));

        await app.WaitForStatusAsync(order, PaymentStatus.NotCharged);
        Assert.Empty(await app.PublishedAsync(order));

        await app.PublishAsync(new VoidPayment(order));
        await app.WaitForMessageAsync(order, nameof(PaymentVoided));
    }

    [Fact]
    public async Task A_release_that_arrives_first_means_nothing_is_ever_charged()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = Guid.NewGuid();

        await app.PublishAsync(new VoidPayment(order));
        await app.PublishAsync(Authorise(order, MockPaymentProvider.Approves));
        var later = await AskAsync(app, MockPaymentProvider.Approves);

        await app.WaitForStatusAsync(later, PaymentStatus.Authorised);
        Assert.Equal(PaymentStatus.NotCharged, (await app.FindAsync(order))!.Status);
        Assert.Equal([nameof(PaymentVoided)], await app.PublishedAsync(order));
        Assert.Null(await ProviderStatusAsync(app, order));
    }

    [Theory]
    [InlineData(MockPaymentProvider.AnswersLate, ProviderStatus.Voided, PaymentStatus.Voided)]
    [InlineData(MockPaymentProvider.NeverAnswers, null, PaymentStatus.NotCharged)]
    public async Task A_release_asked_for_while_the_answer_is_unknown_leaves_nothing_held(
        string token, ProviderStatus? atProvider, PaymentStatus status)
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = await AskAsync(app, token);
        await WaitForNoAnswerAsync(app, order);

        await app.PublishAsync(new VoidPayment(order));
        await ContainerStack.EventuallyAsync(
            async () => (await app.FindAsync(order))!.VoidRequested, "the release is noted");
        app.Clock.Advance(AMinute);
        await ContainerStack.EventuallyAsync(
            async () =>
            {
                // The release of held money is a second step, due at once.
                app.Clock.Advance(TimeSpan.FromSeconds(1));
                return (await app.FindAsync(order))!.Status == status;
            },
            $"the payment is {status}");

        await app.WaitForMessageAsync(order, nameof(PaymentVoided));
        Assert.Equal([nameof(PaymentVoided)], await app.PublishedAsync(order));
        Assert.Equal(atProvider, await ProviderStatusAsync(app, order));
    }

    [Fact]
    public async Task A_call_that_hangs_does_not_hold_up_other_payments()
    {
        await using var app = await PaymentApp.StartAsync(stack, services =>
            services.Configure<PaymentOptions>(options => options.ProviderTimeout = TimeSpan.FromMinutes(5)));
        var hanging = await AskAsync(app, MockPaymentProvider.NeverAnswers);
        await ContainerStack.EventuallyAsync(
            async () => (await app.FindAsync(hanging))?.Attempted == true, "the provider is being asked");

        var other = await AskAsync(app, MockPaymentProvider.Approves);

        await app.WaitForStatusAsync(other, PaymentStatus.Authorised);
        Assert.Equal(PaymentStatus.Pending, (await app.FindAsync(hanging))!.Status);
    }

    [Fact]
    public async Task Held_money_is_released_when_asked()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = await AskAsync(app, MockPaymentProvider.Approves);
        await app.WaitForStatusAsync(order, PaymentStatus.Authorised);

        await app.PublishAsync(new VoidPayment(order));

        await app.WaitForStatusAsync(order, PaymentStatus.Voided);
        Assert.Equal([nameof(PaymentAuthorised), nameof(PaymentVoided)], await app.PublishedAsync(order));
        Assert.Equal(ProviderStatus.Voided, await ProviderStatusAsync(app, order));
    }

    [Fact]
    public async Task A_payment_not_tried_before_its_time_limit_is_never_tried()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = Guid.NewGuid();

        await app.PublishAsync(new AuthorisePayment(order, 250m, MockPaymentProvider.Approves, PaymentApp.Now));

        await app.WaitForStatusAsync(order, PaymentStatus.NotCharged);
        Assert.Null(await ProviderStatusAsync(app, order));
        Assert.False((await app.FindAsync(order))!.Attempted);
    }

    [Fact]
    public async Task A_release_that_keeps_failing_is_left_for_a_person()
    {
        await using var app = await PaymentApp.StartAsync(stack, services =>
            services.Replace(ServiceDescriptor.Singleton<IPaymentProvider>(provider =>
                new CannotRelease(new MockPaymentProvider(
                    provider.GetRequiredService<IServiceScopeFactory>(),
                    provider.GetRequiredService<IOptions<PaymentOptions>>())))));
        var order = await AskAsync(app, MockPaymentProvider.Approves);
        await app.WaitForStatusAsync(order, PaymentStatus.Authorised);

        await app.PublishAsync(new VoidPayment(order));
        for (var attempt = 1; attempt <= Payments.Payment.MaxVoidAttempts; attempt++)
        {
            await ContainerStack.EventuallyAsync(
                async () => (await app.FindAsync(order))!.VoidAttempts == attempt, $"attempt {attempt} failed");
            app.Clock.Advance(AMinute);
        }

        var payment = (await app.FindAsync(order))!;
        Assert.True(payment.NeedsAttention);
        Assert.Null(payment.NextAttemptAt);
        Assert.Equal(PaymentStatus.Authorised, payment.Status);
        Assert.Contains(app.Logs.Entries, entry =>
            entry.Level == Microsoft.Extensions.Logging.LogLevel.Error && entry.Text.Contains("Release failed"));
    }

    private static AuthorisePayment Authorise(Guid order, string token) =>
        new(order, 250m, token, PaymentApp.Now.AddMinutes(5));

    private static async Task<Guid> AskAsync(PaymentApp app, string token)
    {
        var order = Guid.NewGuid();
        await app.PublishAsync(Authorise(order, token));
        return order;
    }

    // Waits until the next try is saved, a minute on, so that moving the clock cannot move that too. A
    // payment being asked about is only held for half a minute.
    private static Task WaitForNoAnswerAsync(PaymentApp app, Guid order) => ContainerStack.EventuallyAsync(
        async () => (await app.FindAsync(order))?.NextAttemptAt > PaymentApp.Now.AddSeconds(30),
        "the next try is saved");

    private static Task<ProviderStatus?> ProviderStatusAsync(PaymentApp app, Guid order) =>
        app.Services.GetRequiredService<IPaymentProvider>()
            .FindAsync(order, TestContext.Current.CancellationToken);

    private sealed class CannotRelease(IPaymentProvider provider) : IPaymentProvider
    {
        public Task<ProviderStatus> AuthoriseAsync(
            Guid key, decimal amount, string token, CancellationToken cancellationToken) =>
            provider.AuthoriseAsync(key, amount, token, cancellationToken);

        public Task<ProviderStatus?> FindAsync(Guid key, CancellationToken cancellationToken) =>
            provider.FindAsync(key, cancellationToken);

        public Task<ProviderStatus> CaptureAsync(Guid key, string token, CancellationToken cancellationToken) =>
            provider.CaptureAsync(key, token, cancellationToken);

        public Task VoidAsync(Guid key, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The provider cannot release it.");
    }
}
