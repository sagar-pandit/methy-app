using Methi.Services.Catalog.Restaurants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Methi.Services.Catalog.Data;

public class MenuSectionConfiguration : IEntityTypeConfiguration<MenuSection>
{
    public void Configure(EntityTypeBuilder<MenuSection> builder)
    {
        builder.ToTable("MenuSections");
        builder.Property(section => section.Name).HasMaxLength(100);
        builder.HasMany(section => section.Items).WithOne().HasForeignKey(item => item.SectionId);
    }
}
