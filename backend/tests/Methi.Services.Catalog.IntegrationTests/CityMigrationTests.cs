using Methi.Services.Catalog.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Methi.Services.Catalog.IntegrationTests;

/// <summary>Restaurants that hold their city as text get a city record.</summary>
public class CityMigrationTests(CatalogFixture catalog)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Existing_restaurants_get_one_city_per_name_with_its_alternative_names()
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseSqlServer(catalog.ConnectionStringTo("methi_catalog_upgrade"))
            .Options;
        await using var database = new CatalogDbContext(options);
        var migrator = database.GetService<IMigrator>();
        await migrator.MigrateAsync("AddVersionsAndOutbox", Cancel);
        await database.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO Restaurants (Id, Name, Cuisine, AddressLine, City, Pincode, IsActive) VALUES
                (NEWID(), 'A', 'Cafe', '1 Road', 'Pune', '411001', 1),
                (NEWID(), 'B', 'Cafe', '2 Road', 'pune', '411001', 1),
                (NEWID(), 'C', 'Cafe', '3 Road', ' Pune ', '411001', 0),
                (NEWID(), 'D', 'Cafe', '4 Road', 'Surat', '395001', 1)
            """,
            Cancel);

        await migrator.MigrateAsync(cancellationToken: Cancel);

        var restaurants = await database.Restaurants.AsNoTracking().OrderBy(row => row.Name).ToListAsync(Cancel);
        Assert.Equal(["Pune", "Pune", "Pune", "Surat"], restaurants.Select(row => row.City.Name));
        Assert.Equal(2, restaurants.Select(row => row.CityId).Distinct().Count());
        Assert.Equal(["Poona"], restaurants[0].City.AlternativeNames);
        Assert.Empty(restaurants[3].City.AlternativeNames);
    }
}
