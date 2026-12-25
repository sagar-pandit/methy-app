using Methy.Services.Catalog.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Methy.Services.Catalog.IntegrationTests.CatalogFixture))]

namespace Methy.Services.Catalog.IntegrationTests;

/// <summary>Catalog running against its own SQL Server container, with the sample data and a fixed clock.</summary>
public sealed class CatalogFixture : IAsyncLifetime
{
    /// <summary>Wednesday 13:00 in India: lunch is being served and the late kitchens are shut.</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 23, 13, 0, 0, TimeSpan.FromHours(5.5));

    private readonly MsSqlContainer _database =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    private WebApplicationFactory<Program> _catalog = null!;
    private string _connectionString = "";

    public HttpClient CreateClient() => _catalog.CreateClient();

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();
        _connectionString = new SqlConnectionStringBuilder(_database.GetConnectionString())
        {
            InitialCatalog = "methy_catalog",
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
    }

    private WebApplicationFactory<Program> StartCatalog() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Default", _connectionString);
            builder.ConfigureTestServices(services => services.Replace(
                ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider(Now))));
        });
}
