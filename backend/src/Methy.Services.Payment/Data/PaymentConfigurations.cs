using Methy.Messaging.Contracts;
using Methy.Services.Payment.Provider;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Methy.Services.Payment.Data;

public class PaymentConfiguration : IEntityTypeConfiguration<Payments.Payment>
{
    public void Configure(EntityTypeBuilder<Payments.Payment> builder)
    {
        builder.ToTable("Payments");
        builder.HasKey(payment => payment.OrderId);
        builder.Property(payment => payment.OrderId).ValueGeneratedNever();
        builder.Property(payment => payment.Amount).HasPrecision(12, 2);
        builder.Property(payment => payment.Token).HasMaxLength(AuthorisePayment.TokenMaxLength);
        builder.Property(payment => payment.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(payment => payment.RowVersion).IsRowVersion();
        builder.HasIndex(payment => payment.NextAttemptAt).HasFilter("[NextAttemptAt] IS NOT NULL");
    }
}

public class ProviderAuthorisationConfiguration : IEntityTypeConfiguration<ProviderAuthorisation>
{
    public void Configure(EntityTypeBuilder<ProviderAuthorisation> builder)
    {
        builder.ToTable("ProviderAuthorisations");
        builder.HasKey(authorisation => authorisation.IdempotencyKey);
        builder.Property(authorisation => authorisation.IdempotencyKey).ValueGeneratedNever();
        builder.Property(authorisation => authorisation.Amount).HasPrecision(12, 2);
        builder.Property(authorisation => authorisation.Status).HasConversion<string>().HasMaxLength(20);
    }
}
