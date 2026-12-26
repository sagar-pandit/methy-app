using Methi.Services.Payment.Data;
using Methi.Services.Payment.Provider;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Methi.Services.Payment.Payments;

/// <summary>
/// Does the work that is due. For each payment: claim it, call the provider with no transaction open,
/// then save what came of it. Payments are worked on side by side, so a slow call holds up only its own.
/// </summary>
public class PaymentProcessor(
    IServiceScopeFactory scopes,
    IPaymentProvider provider,
    IOptions<PaymentOptions> options,
    TimeProvider clock,
    ILogger<PaymentProcessor> logger)
{
    /// <summary>Claims up to <paramref name="room"/> due payments and starts work on each.</summary>
    /// <returns>The work that was started. None of it fails: problems are logged.</returns>
    public async Task<List<Task>> StartDueAsync(int room, CancellationToken cancellationToken)
    {
        var started = new List<Task>();
        foreach (var orderId in await FindDueAsync(room, cancellationToken))
        {
            if (await ClaimAsync(orderId, cancellationToken) is { } job)
            {
                started.Add(ProcessSafelyAsync(job, cancellationToken));
            }
        }

        return started;
    }

    // A payment that could not be saved is taken up again when its claim runs out.
    private async Task ProcessSafelyAsync(Job job, CancellationToken cancellationToken)
    {
        try
        {
            await ProcessAsync(job, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The service is stopping.
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not process the payment for order {OrderId}", job.OrderId);
        }
    }

    private sealed record Job(Guid OrderId, decimal Amount, string Token, bool Release, bool AskedBefore, bool Expired);

    private async Task<List<Guid>> FindDueAsync(int room, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        var now = clock.GetUtcNow();
        return await database.Payments
            .Where(payment => payment.NextAttemptAt <= now)
            .OrderBy(payment => payment.NextAttemptAt)
            .Select(payment => payment.OrderId)
            .Take(room)
            .ToListAsync(cancellationToken);
    }

    // Saved before the provider is called: after a crash the provider is asked what it knows.
    private async Task<Job?> ClaimAsync(Guid orderId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        var now = clock.GetUtcNow();
        var payment = await database.Payments.FindAsync([orderId], cancellationToken);
        if (payment?.NextAttemptAt is not { } due || due > now)
        {
            return null;
        }

        var job = new Job(
            orderId, payment.Amount, payment.Token,
            Release: payment.Status == PaymentStatus.Authorised,
            AskedBefore: payment.Attempted,
            Expired: !payment.MayBeCharged(now));
        payment.Claim(now + options.Value.Claim);
        if (!job.Release && !job.Expired)
        {
            payment.MarkAttempted();
        }

        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return job;
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another copy of the service, or a message, got there first.
            return null;
        }
    }

    private async Task ProcessAsync(Job job, CancellationToken cancellationToken)
    {
        if (job.Release)
        {
            await ReleaseAsync(job, cancellationToken);
            return;
        }

        ProviderStatus? answer;
        try
        {
            answer = await AskAsync(job, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "No answer from the provider for order {OrderId}", job.OrderId);
            await SaveAsync(job.OrderId, (_, payment, now) => payment.RetryAt(now + options.Value.RetryAfter), cancellationToken);
            return;
        }

        await SaveAsync(
            job.OrderId,
            (database, payment, now) =>
            {
                if (answer is { } status)
                {
                    database.Apply(payment, status, now);
                }
                else
                {
                    database.NotCharged(payment);
                }
            },
            cancellationToken);
        logger.LogInformation("Order {OrderId}: the provider says {Answer}", job.OrderId, answer);
    }

    // Null means that the provider holds nothing and is not going to be asked to.
    private async Task<ProviderStatus?> AskAsync(Job job, CancellationToken cancellationToken)
    {
        if (job.AskedBefore
            && await CallAsync(token => provider.FindAsync(job.OrderId, token), cancellationToken) is { } known)
        {
            return known;
        }

        return job.Expired
            ? null
            : await CallAsync<ProviderStatus?>(
                async token => await provider.AuthoriseAsync(job.OrderId, job.Amount, job.Token, token),
                cancellationToken);
    }

    private async Task ReleaseAsync(Job job, CancellationToken cancellationToken)
    {
        try
        {
            await CallAsync(
                async token =>
                {
                    await provider.VoidAsync(job.OrderId, token);
                    return true;
                },
                cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            await RecordReleaseFailureAsync(job.OrderId, exception, cancellationToken);
            return;
        }

        await SaveAsync(job.OrderId, (database, payment, _) => database.Released(payment), cancellationToken);
    }

    private Task RecordReleaseFailureAsync(Guid orderId, Exception exception, CancellationToken cancellationToken) =>
        SaveAsync(
            orderId,
            (_, payment, now) =>
            {
                payment.VoidFailed(now + options.Value.RetryAfter);
                PaymentOutcomes.CountReleaseFailure();
                logger.Log(
                    payment.NeedsAttention ? LogLevel.Error : LogLevel.Warning, exception,
                    "Release failed {Attempts} times for order {OrderId}", payment.VoidAttempts, orderId);
            },
            cancellationToken);

    private async Task<T> CallAsync<T>(Func<CancellationToken, Task<T>> call, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(options.Value.ProviderTimeout);
        return await call(limit.Token);
    }

    // On the payment as it is now: a release may have been asked for while the provider was called.
    private async Task SaveAsync(
        Guid orderId,
        Action<PaymentDbContext, Payment, DateTimeOffset> change,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var scope = scopes.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
            var payment = await database.Payments.SingleAsync(row => row.OrderId == orderId, cancellationToken);
            change(database, payment, clock.GetUtcNow());
            try
            {
                await database.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 3)
            {
                logger.LogDebug("Order {OrderId} changed meanwhile, trying again", orderId);
            }
        }
    }
}
