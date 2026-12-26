using System.Globalization;
using Methi.Services.Catalog.Data;
using Methi.Tests;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.MsSql;
using Testcontainers.RabbitMq;

[assembly: AssemblyFixture(typeof(Methi.Services.Catalog.IntegrationTests.CatalogFixture))]
// All classes share one database, and some tests change it for a moment before putting it back.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace Methi.Services.Catalog.IntegrationTests;

/// <summary>Catalog running against containers of its own, with the sample data and a fixed clock.</summary>
public sealed class CatalogFixture : IAsyncLifetime
{
    /// <summary>Wednesday 13:00 in India: lunch is being served and the late kitchens are shut.</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 23, 13, 0, 0, TimeSpan.FromHours(5.5));

    private readonly MsSqlContainer _database =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    private readonly RabbitMqContainer _broker = new RabbitMqBuilder("rabbitmq:4-management")
        .WithUsername("methi")
        .WithPassword("methi-tests")
        .Build();

    private WebApplicationFactory<Program> _catalog = null!;
    private string _connectionString = "";

    public HttpClient CreateClient() => _catalog.CreateClient();

    public IServiceProvider Services => _catalog.Services;

    /// <summary>A database of its own on the same server, for a test that changes the schema.</summary>
    public string ConnectionStringTo(string database) =>
        new SqlConnectionStringBuilder(_connectionString) { InitialCatalog = database }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_database.StartAsync(), _broker.StartAsync());
        _connectionString = new SqlConnectionStringBuilder(_database.GetConnectionString())
        {
            InitialCatalog = "methi_catalog",
        }.ConnectionString;
        _catalog = StartCatalog();
        await using var scope = _catalog.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
        await LoadSampleDataAsync();
    }

    /// <summary>Runs the script that the local stack uses.</summary>
    public async Task LoadSampleDataAsync()
    {
        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "catalog-sample-data.sql"));
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(script, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<int> CountRowsAsync()
    {
        const string query = """
            SELECT (SELECT COUNT(*) FROM Restaurants) + (SELECT COUNT(*) FROM OpeningPeriods)
                + (SELECT COUNT(*) FROM MenuSections) + (SELECT COUNT(*) FROM MenuItems)
                + (SELECT COUNT(*) FROM Cities) + (SELECT COUNT(*) FROM CityNames)
            """;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(query, connection);
        return (int)(await command.ExecuteScalarAsync())!;
    }

    public async ValueTask DisposeAsync()
    {
        await _catalog.DisposeAsync();
        await _database.DisposeAsync();
        await _broker.DisposeAsync();
    }

    private WebApplicationFactory<Program> StartCatalog() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Default", _connectionString);
            builder.UseSetting("RabbitMQ:Host", _broker.Hostname);
            builder.UseSetting(
                "RabbitMQ:Port", _broker.GetMappedPublicPort(5672).ToString(CultureInfo.InvariantCulture));
            builder.UseSetting("RabbitMQ:VirtualHost", "/");
            builder.UseSetting("RabbitMQ:Username", "methi");
            builder.UseSetting("RabbitMQ:Password", "methi-tests");
            builder.UseSetting("Jwt:Issuer", TestTokens.Issuer);
            builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, TestTokens.Trust);
                services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider(Now)));
            });
        });
}
