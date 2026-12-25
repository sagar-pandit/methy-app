using Methy.Messaging.Store;
using Methy.Services.Catalog.Restaurants;
using Microsoft.EntityFrameworkCore;

namespace Methy.Services.Catalog.Data;

/// <summary>The Catalog database, <c>methy_catalog</c>.</summary>
public class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogDbContext).Assembly);
        modelBuilder.AddOutbox();
    }
}
