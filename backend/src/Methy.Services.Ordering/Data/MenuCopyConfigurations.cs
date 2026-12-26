using Methy.Services.Ordering.MenuCopy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Methy.Services.Ordering.Data;

public class CopiedRestaurantConfiguration : IEntityTypeConfiguration<CopiedRestaurant>
{
    public void Configure(EntityTypeBuilder<CopiedRestaurant> builder)
    {
        builder.ToTable("CopiedRestaurants");
        builder.Property(restaurant => restaurant.Id).ValueGeneratedNever();
        builder.Property(restaurant => restaurant.Version).IsConcurrencyToken();
        builder.Property(restaurant => restaurant.Name).HasMaxLength(100);
        builder.Property(restaurant => restaurant.AddressLine).HasMaxLength(200);
        builder.Property(restaurant => restaurant.City).HasMaxLength(100);
        builder.Property(restaurant => restaurant.Pincode).HasMaxLength(6);
        builder.HasMany(restaurant => restaurant.OpeningPeriods).WithOne().HasForeignKey(period => period.RestaurantId);
    }
}

public class CopiedOpeningPeriodConfiguration : IEntityTypeConfiguration<CopiedOpeningPeriod>
{
    public void Configure(EntityTypeBuilder<CopiedOpeningPeriod> builder)
    {
        builder.ToTable("CopiedOpeningPeriods");
        builder.Property(period => period.OpensAt).HasPrecision(0);
        builder.Property(period => period.ClosesAt).HasPrecision(0);
    }
}

// No link to the restaurant: an item may arrive before the restaurant it belongs to.
public class CopiedMenuItemConfiguration : IEntityTypeConfiguration<CopiedMenuItem>
{
    public void Configure(EntityTypeBuilder<CopiedMenuItem> builder)
    {
        builder.ToTable("CopiedMenuItems");
        builder.Property(item => item.Id).ValueGeneratedNever();
        builder.Property(item => item.Version).IsConcurrencyToken();
        builder.Property(item => item.Name).HasMaxLength(100);
        builder.Property(item => item.Price).HasPrecision(10, 2);
        builder.HasIndex(item => item.RestaurantId);
    }
}
