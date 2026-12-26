using Methi.Messaging.Contracts;
using Methi.Services.Payment.Payments;
using Methi.Services.Payment.Provider;
using Methi.Tests;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Payment.IntegrationTests;

public class AuthorisationTests(ContainerStack stack)
{
    [Theory]
    [InlineData(MockPaymentProvider.Approves, PaymentStatus.Authorised, nameof(PaymentAuthorised))]
    [InlineData(MockPaymentProvider.Declines, PaymentStatus.Declined, nameof(PaymentDeclined))]
    [InlineData("tok_something_else", PaymentStatus.Declined, nameof(PaymentDeclined))]
    public async Task The_providers_answer_is_published(string token, PaymentStatus status, string message)
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = Guid.NewGuid();

        await app.PublishAsync(Authorise(order, token));

        await app.WaitForMessageAsync(order, message);
        Assert.Equal(status, (await app.FindAsync(order))!.Status);
        Assert.Equal([message], await app.PublishedAsync(order));
    }

    [Fact]
    public async Task A_repeated_command_holds_the_money_once()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var order = Guid.NewGuid();
        var later = Guid.NewGuid();

        await app.PublishAsync(Authorise(order, MockPaymentProvider.Approves));
        await app.PublishAsync(Authorise(order, MockPaymentProvider.Approves));
        await app.PublishAsync(Authorise(later, MockPaymentProvider.Approves));

        // Commands are read in order, so both copies have been read by now.
        await app.WaitForStatusAsync(later, PaymentStatus.Authorised);
        await app.WaitForStatusAsync(order, PaymentStatus.Authorised);
        Assert.Single(await app.PublishedAsync(order));
        Assert.Equal(2, await app.QueryAsync(database => database.ProviderAuthorisations.CountAsync()));
    }

    [Fact]
    public async Task The_payment_reference_is_not_logged()
    {
        await using var app = await PaymentApp.StartAsync(stack);
        var approved = Guid.NewGuid();
        var unanswered = Guid.NewGuid();

        await app.PublishAsync(Authorise(approved, MockPaymentProvider.Approves));
        await app.PublishAsync(Authorise(unanswered, MockPaymentProvider.NeverAnswers));

        await app.WaitForStatusAsync(approved, PaymentStatus.Authorised);
        await ContainerStack.EventuallyAsync(
            () => Task.FromResult(app.Logs.Entries.Any(entry => entry.Text.Contains("No answer"))),
            "the missing answer is logged");
        Assert.DoesNotContain(app.Logs.Entries, entry =>
            entry.Text.Contains(MockPaymentProvider.Approves) || entry.Text.Contains(MockPaymentProvider.NeverAnswers));
    }

    private static AuthorisePayment Authorise(Guid order, string token) =>
        new(order, 250m, token, PaymentApp.Now.AddMinutes(5));
}
