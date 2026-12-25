using Methy.Messaging.Rabbit;
using Microsoft.Extensions.Options;

namespace Methy.Services.Payment.Payments;

/// <summary>Looks for due payments, again and again.</summary>
public class PaymentWorker(
    PaymentProcessor processor,
    IOptions<PaymentOptions> options,
    IOptions<RabbitOptions> rabbit,
    ILogger<PaymentWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Without a broker there is nothing to do, as in tests of the web side alone.
        if (!rabbit.Value.IsEnabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await processor.ProcessDueAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Could not process payments");
            }

            await Task.Delay(options.Value.Poll, stoppingToken);
        }
    }
}
