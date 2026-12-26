namespace Methi.Messaging.Contracts;

/// <summary>Where a message is sent. The names match api/messaging.asyncapi.yml.</summary>
public sealed record MessageRoute(string Exchange, string RoutingKey)
{
    /// <summary>Events have any number of subscribers.</summary>
    public const string Events = "methi.events";

    /// <summary>Commands have one receiver.</summary>
    public const string Commands = "methi.commands";
}

/// <summary>A command or event that services exchange.</summary>
public interface IMessage
{
    static abstract MessageRoute Route { get; }

    /// <summary>What is wrong with the content. A message with a problem is never handled.</summary>
    IEnumerable<string> Problems();
}

/// <summary>A message whose body is cleared from the outbox once it is sent.</summary>
public interface ISensitiveMessage;
