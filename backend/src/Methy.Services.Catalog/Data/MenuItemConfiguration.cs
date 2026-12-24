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
        builder.Property(item => item.Description).HasMaxLength(500);
        builder.Property(item => item.Price).HasPrecision(10, 2);
    }
}
