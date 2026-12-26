using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;
using Testcontainers.RabbitMq;

[assembly: AssemblyFixture(typeof(Methi.Tests.ContainerStack))]

namespace Methi.Tests;

/// <summary>
/// One SQL Server and one RabbitMQ for a test project. Each test takes a database and a virtual host of
/// its own, so tests cannot see each other's rows or messages.
/// </summary>
public sealed class ContainerStack : IAsyncLifetime
{
    private const string User = "methi";
    private const string Password = "methi-tests";

    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management")
        .WithUsername(User)
        .WithPassword(Password)
        .Build();

    public async ValueTask InitializeAsync() => await Task.WhenAll(_sql.StartAsync(), _rabbit.StartAsync());

    public async ValueTask DisposeAsync()
    {
        await _sql.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    private static readonly SemaphoreSlim CreatingDatabase = new(1, 1);

    /// <summary>
    /// Runs one database creation at a time. SQL Server refuses to create two at once, and test classes
    /// run side by side.
    /// </summary>
    public static async Task CreateDatabaseAsync(Func<Task> create)
    {
        await CreatingDatabase.WaitAsync();
        try
        {
            await create();
        }
        finally
        {
            CreatingDatabase.Release();
        }
    }

    /// <summary>A connection string for a database that does not exist yet.</summary>
    public string NewDatabase() => new SqlConnectionStringBuilder(_sql.GetConnectionString())
    {
        InitialCatalog = $"test_{Guid.NewGuid():N}",
    }.ConnectionString;

    /// <summary>The settings of a new, empty virtual host, with retries after a fraction of a second.</summary>
    public async Task<Dictionary<string, string?>> NewBrokerAsync()
    {
        var name = $"test_{Guid.NewGuid():N}";
        await RunAsync("rabbitmqctl", "add_vhost", name);
        await RunAsync("rabbitmqctl", "set_permissions", "-p", name, User, ".*", ".*", ".*");
        return new Dictionary<string, string?>
        {
            ["RabbitMQ:Host"] = _rabbit.Hostname,
            ["RabbitMQ:Port"] = _rabbit.GetMappedPublicPort(5672).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["RabbitMQ:VirtualHost"] = name,
            ["RabbitMQ:Username"] = User,
            ["RabbitMQ:Password"] = Password,
            ["RabbitMQ:RetryDelays:0"] = "00:00:00.100",
            ["RabbitMQ:RetryDelays:1"] = "00:00:00.200",
            ["RabbitMQ:RetryDelays:2"] = "00:00:00.300",
        };
    }

    /// <summary>Waits for something that happens in the background.</summary>
    public static async Task EventuallyAsync(Func<Task<bool>> condition, string what, int seconds = 30)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, $"Timed out waiting until {what}.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    private async Task RunAsync(params string[] command)
    {
        var result = await _rabbit.ExecAsync(command);
        Assert.True(result.ExitCode == 0, result.Stderr);
    }
}
