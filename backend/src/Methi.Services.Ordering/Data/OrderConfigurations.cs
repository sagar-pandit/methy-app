using Methi.Services.Ordering.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Methi.Services.Ordering.Data;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.Property(order => order.Id).ValueGeneratedNever();
        builder.Property(order => order.CustomerId).HasMaxLength(100);
        builder.Property(order => order.RestaurantName).HasMaxLength(100);
        builder.Property(order => order.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(order => order.CancellationReason).HasConversion<string>().HasMaxLength(30);
        builder.Property(order => order.Total).HasPrecision(12, 2);
        builder.Property(order => order.AddressLine).HasMaxLength(200);
        builder.Property(order => order.City).HasMaxLength(100);
        builder.Property(order => order.Pincode).HasMaxLength(6);
        builder.Property(order => order.Phone).HasMaxLength(10);
        builder.Property(order => order.RequestHash).HasMaxLength(64);
        builder.Property(order => order.RowVersion).IsRowVersion();
        builder.HasMany(order => order.Lines).WithOne().HasForeignKey(line => line.OrderId);
        builder.HasIndex(order => new { order.CustomerId, order.IdempotencyKey }).IsUnique();
        builder.HasIndex(order => new { order.CustomerId, order.PlacedAt });
        builder.HasIndex(order => new { order.Status, order.DeadlineAt });
        builder.HasIndex(order => new { order.RestaurantId, order.Status, order.ReachedRestaurantAt });
    }
}

public class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder)
    {
        builder.ToTable("OrderLines");
        builder.HasKey(line => new { line.OrderId, line.ItemId });
        builder.Property(line => line.Name).HasMaxLength(100);
        builder.Property(line => line.UnitPrice).HasPrecision(10, 2);
    }
}
