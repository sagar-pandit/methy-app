using Methi.Services.Catalog.Restaurants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Methi.Services.Catalog.Data;

public class OpeningPeriodConfiguration : IEntityTypeConfiguration<OpeningPeriod>
{
    public void Configure(EntityTypeBuilder<OpeningPeriod> builder)
    {
        builder.ToTable("OpeningPeriods");
        // Whole seconds, as the API contract describes the times.
        builder.Property(period => period.OpensAt).HasPrecision(0);
        builder.Property(period => period.ClosesAt).HasPrecision(0);
        builder.HasIndex(period => new { period.RestaurantId, period.Day });
    }
}
