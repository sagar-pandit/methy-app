using Methy.Messaging.Store;
using Methy.Services.Ordering.Baskets;
using Methy.Services.Ordering.MenuCopy;
using Methy.Services.Ordering.Orders;
using Microsoft.EntityFrameworkCore;

namespace Methy.Services.Ordering.Data;

/// <summary>The Ordering database, <c>methy_ordering</c>.</summary>
public class OrderingDbContext(DbContextOptions<OrderingDbContext> options) : DbContext(options)
{
    public DbSet<CopiedRestaurant> Restaurants => Set<CopiedRestaurant>();
    public DbSet<CopiedMenuItem> MenuItems => Set<CopiedMenuItem>();
    public DbSet<Basket> Baskets => Set<Basket>();
    public DbSet<CustomerDetails> CustomerDetails => Set<CustomerDetails>();
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrderingDbContext).Assembly);
        modelBuilder.AddOutbox();
        modelBuilder.AddInbox();
    }
}
