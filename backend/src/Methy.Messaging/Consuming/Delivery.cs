using System.Globalization;
using System.Text;
using RabbitMQ.Client;

namespace Methy.Messaging.Consuming;

/// <summary>A copy of one received message. The broker's buffer is reused once the callback returns.</summary>
internal sealed record Delivery(
    ulong Tag, string Type, string? MessageId, string? TraceParent, int Attempts, byte[] Body)
{
    public const string AttemptsHeader = "x-attempts";
    public const string ErrorHeader = "x-error";

    public static Delivery From(ulong tag, IReadOnlyBasicProperties properties, ReadOnlyMemory<byte> body) => new(
        tag,
        properties.Type ?? "",
        properties.MessageId,
        ReadText(properties, "traceparent"),
        int.TryParse(ReadText(properties, AttemptsHeader), CultureInfo.InvariantCulture, out var attempts) ? attempts : 0,
        body.ToArray());

    /// <summary>The same message again, for a retry or dead-letter queue.</summary>
    public BasicProperties Properties(int attempts, string? error)
    {
        var headers = new Dictionary<string, object?>
        {
            ["traceparent"] = TraceParent,
            [AttemptsHeader] = attempts.ToString(CultureInfo.InvariantCulture),
        };
        if (error is not null)
        {
            headers[ErrorHeader] = error;
        }

        return new BasicProperties
        {
            MessageId = MessageId,
            Type = Type,
            ContentType = "application/json",
            Persistent = true,
            Headers = headers,
        };
    }

    // Header text arrives as bytes.
    private static string? ReadText(IReadOnlyBasicProperties properties, string name) =>
        properties.Headers?.TryGetValue(name, out var value) == true
            ? value is byte[] bytes ? Encoding.UTF8.GetString(bytes) : value?.ToString()
            : null;
}
