using Methi.Messaging.Store;
using Methi.Services.Catalog.Cities;
using Methi.Services.Catalog.Restaurants;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Catalog.Data;

/// <summary>The Catalog database, <c>methi_catalog</c>.</summary>
public class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();

    public DbSet<City> Cities => Set<City>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogDbContext).Assembly);
        modelBuilder.AddOutbox();
    }
}
