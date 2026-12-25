using Methy.Messaging.Store;
using Methy.Services.Payment.Provider;
using Microsoft.EntityFrameworkCore;

namespace Methy.Services.Payment.Data;

/// <summary>The Payment database, <c>methy_payment</c>.</summary>
public class PaymentDbContext(DbContextOptions<PaymentDbContext> options) : DbContext(options)
{
    public DbSet<Payments.Payment> Payments => Set<Payments.Payment>();
    public DbSet<ProviderAuthorisation> ProviderAuthorisations => Set<ProviderAuthorisation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PaymentDbContext).Assembly);
        modelBuilder.AddOutbox();
        modelBuilder.AddInbox();
    }
}
