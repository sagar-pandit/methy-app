using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Methi.Messaging.Rabbit;

/// <summary>Ready only while the broker can be reached.</summary>
public class RabbitHealthCheck(RabbitConnection connection, IOptions<RabbitOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!options.Value.IsEnabled)
        {
            return HealthCheckResult.Unhealthy("No broker is configured.");
        }

        await using var channel = await connection.CreateChannelAsync(cancellationToken);
        return channel.IsOpen ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
    }
}
