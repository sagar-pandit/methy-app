using Methi.Services.Catalog.Restaurants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Methi.Services.Catalog.Data;

public class RestaurantConfiguration : IEntityTypeConfiguration<Restaurant>
{
    public void Configure(EntityTypeBuilder<Restaurant> builder)
    {
        builder.ToTable("Restaurants", table => table.HasCheckConstraint(
            "CK_Restaurants_Pincode", "[Pincode] LIKE '[1-9][0-9][0-9][0-9][0-9][0-9]'"));
        builder.Property(restaurant => restaurant.Name).HasMaxLength(100);
        builder.Property(restaurant => restaurant.Version).IsConcurrencyToken().HasDefaultValue(1);
        builder.Property(restaurant => restaurant.Cuisine).HasMaxLength(50);
        builder.Property(restaurant => restaurant.AddressLine).HasMaxLength(200);
        builder.Property(restaurant => restaurant.Pincode).HasMaxLength(6).IsFixedLength().IsUnicode(false);
        builder.HasIndex(restaurant => new { restaurant.IsActive, restaurant.Name });
        builder.HasIndex(restaurant => new { restaurant.CityId, restaurant.IsActive, restaurant.Name });
        builder.HasIndex(restaurant => new { restaurant.CityId, restaurant.Name, restaurant.AddressLine }).IsUnique();
        builder.HasOne(restaurant => restaurant.City).WithMany().HasForeignKey(restaurant => restaurant.CityId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(restaurant => restaurant.City).AutoInclude();
        builder.HasMany(restaurant => restaurant.OpeningPeriods).WithOne().HasForeignKey(period => period.RestaurantId);
        builder.HasMany(restaurant => restaurant.MenuSections).WithOne().HasForeignKey(section => section.RestaurantId);
    }
}
