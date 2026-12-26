namespace Methy.Messaging.Rabbit;

/// <summary>The <c>RabbitMQ</c> section of the settings.</summary>
public class RabbitOptions
{
    public const string Section = "RabbitMQ";

    /// <summary>Empty switches the service's background work off, as in tests without a broker.</summary>
    public string Host { get; set; } = "";

    public int Port { get; set; } = 5672;
    public string VirtualHost { get; set; } = "methy";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";

    /// <summary>How long a failed message waits before each of the three steps of retries.</summary>
    public TimeSpan[] RetryDelays { get; set; } = [];

    public bool IsEnabled => !string.IsNullOrEmpty(Host);
}
