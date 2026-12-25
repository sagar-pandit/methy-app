namespace Methy.Messaging.Contracts;

/// <summary>The input rules in specs/004-place-and-pay-order/data-model.md.</summary>
internal static class Rules
{
    public static IEnumerable<string> Id(Guid value, string name) =>
        value == Guid.Empty ? [$"{name} is empty"] : [];

    public static IEnumerable<string> Version(int value) => value < 1 ? ["Version is below 1"] : [];

    public static IEnumerable<string> Money(decimal value, string name) =>
        value <= 0 ? [$"{name} is not above zero"] : [];

    public static IEnumerable<string> Text(string? value, int maxLength, string name) =>
        string.IsNullOrWhiteSpace(value) || value.Length > maxLength ? [$"{name} is missing or too long"] : [];
}
