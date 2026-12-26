using System.Text.RegularExpressions;

namespace Methi.Messaging.Contracts;

/// <summary>Command: hold the money for an order. The only message with the payment reference.</summary>
public sealed partial record AuthorisePayment(
    Guid OrderId, decimal Amount, string PaymentToken, DateTimeOffset ExpiresAt) : IMessage, ISensitiveMessage
{
    public const int TokenMaxLength = 100;
    public const string TokenPattern = "^tok_[a-z_]+$";

    public static MessageRoute Route => new(MessageRoute.Commands, "payment.authorise");

    public IEnumerable<string> Problems() =>
    [
        .. Rules.Id(OrderId, nameof(OrderId)),
        .. Rules.Money(Amount, nameof(Amount)),
        .. IsToken(PaymentToken) ? Array.Empty<string>() : [$"{nameof(PaymentToken)} is not valid"],
        .. ExpiresAt == default ? [$"{nameof(ExpiresAt)} is missing"] : Array.Empty<string>(),
    ];

    // Never prints the reference, in case a whole message is ever logged.
    public override string ToString() => $"AuthorisePayment for order {OrderId}";

    private static bool IsToken(string? token) =>
        token is { Length: <= TokenMaxLength } && Token().IsMatch(token);

    [GeneratedRegex(TokenPattern)]
    private static partial Regex Token();
}

/// <summary>Command: release any money held for an order.</summary>
public sealed record VoidPayment(Guid OrderId) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Commands, "payment.void");

    public IEnumerable<string> Problems() => Rules.Id(OrderId, nameof(OrderId));
}

public sealed record PaymentAuthorised(Guid OrderId) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Events, "payment.authorised");

    public IEnumerable<string> Problems() => Rules.Id(OrderId, nameof(OrderId));
}

public sealed record PaymentDeclined(Guid OrderId) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Events, "payment.declined");

    public IEnumerable<string> Problems() => Rules.Id(OrderId, nameof(OrderId));
}

public sealed record PaymentVoided(Guid OrderId) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Events, "payment.voided");

    public IEnumerable<string> Problems() => Rules.Id(OrderId, nameof(OrderId));
}

/// <summary>Command: take the money held for an order.</summary>
public sealed record CapturePayment(Guid OrderId) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Commands, "payment.capture");

    public IEnumerable<string> Problems() => Rules.Id(OrderId, nameof(OrderId));
}

/// <summary>The money is taken.</summary>
public sealed record PaymentCaptured(Guid OrderId) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Events, "payment.captured");

    public IEnumerable<string> Problems() => Rules.Id(OrderId, nameof(OrderId));
}

/// <summary>The money cannot be taken.</summary>
public sealed record CaptureFailed(Guid OrderId) : IMessage
{
    public static MessageRoute Route => new(MessageRoute.Events, "payment.capture-failed");

    public IEnumerable<string> Problems() => Rules.Id(OrderId, nameof(OrderId));
}
