using Methi.Messaging.Store;
using Methi.Services.Payment.Provider;
using Microsoft.EntityFrameworkCore;

namespace Methi.Services.Payment.Data;

/// <summary>The Payment database, <c>methi_payment</c>.</summary>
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
