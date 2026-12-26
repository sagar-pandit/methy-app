namespace Methi.Services.Payment.Provider;

/// <summary>
/// The company that holds the customer's money. Every call carries an idempotency key, so that asking
/// twice does the work once.
/// </summary>
public interface IPaymentProvider
{
    Task<ProviderStatus> AuthoriseAsync(Guid key, decimal amount, string token, CancellationToken cancellationToken);

    /// <summary>What the provider knows about a key, or null if it has never acted on it.</summary>
    Task<ProviderStatus?> FindAsync(Guid key, CancellationToken cancellationToken);

    /// <summary>Takes held money. The reference says how the mock behaves.</summary>
    Task<ProviderStatus> CaptureAsync(Guid key, string token, CancellationToken cancellationToken);

    Task VoidAsync(Guid key, CancellationToken cancellationToken);
}
