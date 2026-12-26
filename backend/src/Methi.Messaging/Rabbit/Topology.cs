using Methi.Messaging.Contracts;
using RabbitMQ.Client;

namespace Methi.Messaging.Rabbit;

/// <summary>
/// Every exchange and queue. Each service declares all of them before it sends anything, so that a
/// message always has a queue, whichever service starts first (research.md, R2).
/// </summary>
public static class Topology
{
    public const string Ordering = "methi.ordering";
    public const string Payment = "methi.payment";
    public const string Notification = "methi.notification";
    public const string Delivery = "methi.delivery";

    public const int AttemptsPerDelay = 3;

    private static readonly TimeSpan[] DefaultDelays =
        [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(5)];

    // Nothing reads these two queues yet, so their messages expire.
    private static readonly TimeSpan UnreadFor = TimeSpan.FromHours(24);

    public static string RetryQueue(string queue, int step) => $"{queue}.retry.{step}";

    public static string DeadLetterQueue(string queue) => $"{queue}.dead";

    public static async Task DeclareAsync(IChannel channel, TimeSpan[] delays, CancellationToken cancellationToken)
    {
        delays = delays.Length == 0 ? DefaultDelays : delays;
        await channel.ExchangeDeclareAsync(
            MessageRoute.Events, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(
            MessageRoute.Commands, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        await DeclareConsumedAsync(
            channel, Ordering, delays, cancellationToken,
            RestaurantChanged.Route, MenuChanged.Route, StaffChanged.Route,
            PaymentAuthorised.Route, PaymentDeclined.Route, PaymentVoided.Route,
            PaymentCaptured.Route, CaptureFailed.Route);
        await DeclareConsumedAsync(
            channel, Payment, delays, cancellationToken,
            AuthorisePayment.Route, VoidPayment.Route, CapturePayment.Route);
        await DeclareUnreadAsync(
            channel, Notification, cancellationToken,
            OrderAwaitingRestaurant.Route, OrderCancelled.Route, OrderConfirmed.Route, OrderReady.Route);
        await DeclareUnreadAsync(
            channel, Delivery, cancellationToken, OrderCancelled.Route, OrderConfirmed.Route, OrderReady.Route);
    }

    private static async Task DeclareConsumedAsync(
        IChannel channel, string queue, TimeSpan[] delays, CancellationToken cancellationToken,
        params MessageRoute[] routes)
    {
        await DeclareQueueAsync(channel, queue, arguments: null, cancellationToken);
        await BindAsync(channel, queue, routes, cancellationToken);
        await DeclareQueueAsync(channel, DeadLetterQueue(queue), arguments: null, cancellationToken);
        for (var step = 1; step <= delays.Length; step++)
        {
            // After the delay the broker sends the message back to the service's own queue.
            var arguments = new Dictionary<string, object?>
            {
                ["x-message-ttl"] = (long)delays[step - 1].TotalMilliseconds,
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = queue,
            };
            await DeclareQueueAsync(channel, RetryQueue(queue, step), arguments, cancellationToken);
        }
    }

    private static async Task DeclareUnreadAsync(
        IChannel channel, string queue, CancellationToken cancellationToken, params MessageRoute[] routes)
    {
        var arguments = new Dictionary<string, object?> { ["x-message-ttl"] = (long)UnreadFor.TotalMilliseconds };
        await DeclareQueueAsync(channel, queue, arguments, cancellationToken);
        await BindAsync(channel, queue, routes, cancellationToken);
    }

    private static Task DeclareQueueAsync(
        IChannel channel, string queue, Dictionary<string, object?>? arguments, CancellationToken cancellationToken) =>
        channel.QueueDeclareAsync(
            queue, durable: true, exclusive: false, autoDelete: false, arguments,
            cancellationToken: cancellationToken);

    private static async Task BindAsync(
        IChannel channel, string queue, MessageRoute[] routes, CancellationToken cancellationToken)
    {
        foreach (var route in routes)
        {
            await channel.QueueBindAsync(
                queue, route.Exchange, route.RoutingKey, cancellationToken: cancellationToken);
        }
    }
}
