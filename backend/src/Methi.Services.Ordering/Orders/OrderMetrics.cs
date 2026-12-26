using Prometheus;

namespace Methi.Services.Ordering.Orders;

public static class OrderMetrics
{
    private static readonly Counter Orders = Metrics.CreateCounter(
        "methi_orders_total", "Orders that have entered each status.", "status");

    private static readonly Counter Answers = Metrics.CreateCounter(
        "methi_staff_answers_total", "What restaurant staff said about orders.", "answer", "outcome");

    private static readonly Counter Overdue = Metrics.CreateCounter(
        "methi_capture_overdue_total", "Orders whose money was not taken in time.");

    public static void Count(OrderStatus status) => Orders.WithLabels(status.ToString()).Inc();

    public static void Answered(string answer, AnswerOutcome outcome) =>
        Answers.WithLabels(answer, outcome.ToString()).Inc();

    public static void CaptureOverdue() => Overdue.Inc();
}
