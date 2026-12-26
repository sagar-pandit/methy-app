using Methy.Messaging.Rabbit;
using Microsoft.Extensions.Options;

namespace Methy.Services.Payment.Payments;

/// <summary>Looks for due payments, again and again, without waiting for those already started.</summary>
public class PaymentWorker(
    PaymentProcessor processor,
    IOptions<PaymentOptions> options,
    IOptions<RabbitOptions> rabbit,
    ILogger<PaymentWorker> logger) : BackgroundService
{
    /// <summary>How many payments one copy of the service works on at the same time.</summary>
    private const int AtOnce = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Without a broker there is nothing to do, as in tests of the web side alone.
        if (!rabbit.Value.IsEnabled)
        {
            return;
        }

        var running = new List<Task>();
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                running.RemoveAll(work => work.IsCompleted);
                try
                {
                    running.AddRange(await processor.StartDueAsync(AtOnce - running.Count, stoppingToken));
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning(exception, "Could not process payments");
                }

                await Task.Delay(options.Value.Poll, stoppingToken);
            }
        }
        finally
        {
            // So that stopping the service does not cut off work that is being saved.
            await Task.WhenAll(running);
        }
    }
}
