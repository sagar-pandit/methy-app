using Methi.Services.Catalog.Cities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Methi.Services.Catalog.Data;

public class CityConfiguration : IEntityTypeConfiguration<City>, IEntityTypeConfiguration<CityName>
{
    public void Configure(EntityTypeBuilder<City> builder)
    {
        builder.ToTable("Cities");
        builder.Ignore(city => city.Name);
        builder.Ignore(city => city.AlternativeNames);
        builder.Property(city => city.RowVersion).IsRowVersion();
        builder.HasMany(city => city.Names).WithOne().HasForeignKey(name => name.CityId);
        // A city is never read without its names.
        builder.Navigation(city => city.Names).AutoInclude();
    }

    public void Configure(EntityTypeBuilder<CityName> builder)
    {
        builder.ToTable("CityNames");
        // The database ignores case, so this also stops "pune" beside "Pune".
        builder.HasKey(name => name.Name);
        builder.Property(name => name.Name).HasMaxLength(CityName.MaximumLength);
        builder.HasIndex(name => name.CityId).IsUnique().HasFilter("[IsPrimary] = 1")
            .HasDatabaseName("IX_CityNames_CityId_Primary");
        builder.HasIndex(name => name.CityId, "IX_CityNames_CityId");
    }
}
