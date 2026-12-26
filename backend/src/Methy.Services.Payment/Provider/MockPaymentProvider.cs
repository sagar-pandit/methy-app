using Methy.Services.Payment.Data;
using Methy.Services.Payment.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Methy.Services.Payment.Provider;

/// <summary>
/// A pretend provider (research.md, R6). The payment reference says how it behaves. It keeps what it
/// has done in its own table, so that it still knows after a restart.
/// </summary>
public class MockPaymentProvider(IServiceScopeFactory scopes, IOptions<PaymentOptions> options) : IPaymentProvider
{
    public const string Approves = "tok_approve";
    public const string Declines = "tok_decline";

    /// <summary>Holds the money, then answers too slowly.</summary>
    public const string AnswersLate = "tok_late";

    /// <summary>Does nothing and never answers.</summary>
    public const string NeverAnswers = "tok_no_answer";

    public async Task<ProviderStatus> AuthoriseAsync(
        Guid key, decimal amount, string token, CancellationToken cancellationToken)
    {
        if (await FindAsync(key, cancellationToken) is { } known)
        {
            return known;
        }

        if (token == NeverAnswers)
        {
            await StayQuietAsync(cancellationToken);
        }

        // An unknown reference is declined.
        var status = token is Approves or AnswersLate ? ProviderStatus.Approved : ProviderStatus.Declined;
        await UseAsync(
            database => database.Add(new ProviderAuthorisation
            {
                IdempotencyKey = key,
                Amount = amount,
                Status = status,
            }),
            cancellationToken);
        if (token == AnswersLate)
        {
            await StayQuietAsync(cancellationToken);
        }

        return status;
    }

    public async Task<ProviderStatus?> FindAsync(Guid key, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        var authorisation = await database.ProviderAuthorisations
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.IdempotencyKey == key, cancellationToken);
        return authorisation?.Status;
    }

    public Task VoidAsync(Guid key, CancellationToken cancellationToken) => UseAsync(
        database =>
        {
            if (database.ProviderAuthorisations.Find(key) is { } authorisation)
            {
                authorisation.Status = ProviderStatus.Voided;
            }
        },
        cancellationToken);

    // Waits past the caller's limit, which ends the call.
    private Task StayQuietAsync(CancellationToken cancellationToken) =>
        Task.Delay(options.Value.ProviderTimeout * 3, cancellationToken);

    private async Task UseAsync(Action<PaymentDbContext> change, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        change(database);
        await database.SaveChangesAsync(cancellationToken);
    }
}
