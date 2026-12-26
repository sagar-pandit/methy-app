using Methi.Services.Ordering.Baskets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Methi.Services.Ordering.Data;

public class BasketConfiguration : IEntityTypeConfiguration<Basket>
{
    public void Configure(EntityTypeBuilder<Basket> builder)
    {
        builder.ToTable("Baskets");
        builder.HasKey(basket => basket.CustomerId);
        builder.Property(basket => basket.CustomerId).HasMaxLength(100);
        builder.Property(basket => basket.RowVersion).IsRowVersion();
        builder.HasMany(basket => basket.Lines).WithOne().HasForeignKey(line => line.CustomerId);
    }
}

public class BasketLineConfiguration : IEntityTypeConfiguration<BasketLine>
{
    public void Configure(EntityTypeBuilder<BasketLine> builder)
    {
        builder.ToTable("BasketLines", table => table.HasCheckConstraint(
            "CK_BasketLines_Quantity", $"[Quantity] BETWEEN 1 AND {Basket.MaxOfOneItem}"));
        builder.HasKey(line => new { line.CustomerId, line.ItemId });
    }
}

public class CustomerDetailsConfiguration : IEntityTypeConfiguration<CustomerDetails>
{
    public void Configure(EntityTypeBuilder<CustomerDetails> builder)
    {
        builder.ToTable("CustomerDetails");
        builder.HasKey(details => details.CustomerId);
        builder.Property(details => details.CustomerId).HasMaxLength(100);
        builder.Property(details => details.AddressLine).HasMaxLength(200);
        builder.Property(details => details.City).HasMaxLength(100);
        builder.Property(details => details.Pincode).HasMaxLength(6);
        builder.Property(details => details.Phone).HasMaxLength(10);
    }
}
