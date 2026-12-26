using Methi.Messaging.Store;
using Methi.Services.Ordering.Baskets;
using Methi.Services.Ordering.MenuCopy;
using Methi.Services.Ordering.Orders;
using Methi.Services.Ordering.StaffOrders;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Ordering.Data;

/// <summary>The Ordering database, <c>methi_ordering</c>.</summary>
public class OrderingDbContext(DbContextOptions<OrderingDbContext> options) : DbContext(options)
{
    public DbSet<CopiedRestaurant> Restaurants => Set<CopiedRestaurant>();
    public DbSet<CopiedMenuItem> MenuItems => Set<CopiedMenuItem>();
    public DbSet<Basket> Baskets => Set<Basket>();
    public DbSet<CustomerDetails> CustomerDetails => Set<CustomerDetails>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<StaffCopy> Staff => Set<StaffCopy>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrderingDbContext).Assembly);
        modelBuilder.AddOutbox();
        modelBuilder.AddInbox();
    }
}
