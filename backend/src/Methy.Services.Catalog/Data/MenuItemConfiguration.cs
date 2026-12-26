using Methy.Services.Catalog.Restaurants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Methy.Services.Catalog.Data;

public class MenuItemConfiguration : IEntityTypeConfiguration<MenuItem>
{
    public void Configure(EntityTypeBuilder<MenuItem> builder)
    {
        builder.ToTable("MenuItems", table => table.HasCheckConstraint("CK_MenuItems_Price", "[Price] > 0"));
        builder.Property(item => item.Name).HasMaxLength(100);
        // A change that started from an older version is refused.
        builder.Property(item => item.Version).IsConcurrencyToken().HasDefaultValue(1);
        builder.Property(item => item.Description).HasMaxLength(500);
        builder.Property(item => item.Price).HasPrecision(10, 2);
    }
}
