using System.Diagnostics;
using Prometheus;

namespace Methy.Messaging;

/// <summary>Traces and counters for messages (research.md, R12).</summary>
internal static class MessagingTelemetry
{
    public static readonly ActivitySource Source = new("Methy.Messaging");

    public static readonly Counter Published = Metrics.CreateCounter(
        "methy_messages_published_total", "Messages the broker accepted.", "type");

    public static readonly Counter Unroutable = Metrics.CreateCounter(
        "methy_messages_unroutable_total", "Messages that no queue accepted.", "type");

    public static readonly Counter Consumed = Metrics.CreateCounter(
        "methy_messages_consumed_total", "Messages received, by what became of them.", "type", "outcome");

    /// <summary>Continues the trace that the message carries.</summary>
    public static Activity? Start(string name, ActivityKind kind, string? traceParent) =>
        ActivityContext.TryParse(traceParent, null, out var parent)
            ? Source.StartActivity(name, kind, parent)
            : Source.StartActivity(name, kind);
}
