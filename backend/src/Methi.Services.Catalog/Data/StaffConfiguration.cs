using Methi.Messaging.Contracts;
using Methi.Services.Catalog.Staffing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Methi.Services.Catalog.Data;

public class StaffConfiguration : IEntityTypeConfiguration<Staff>
{
    public void Configure(EntityTypeBuilder<Staff> builder)
    {
        builder.ToTable("Staff");
        builder.HasKey(staff => staff.UserId);
        builder.Property(staff => staff.UserId).HasMaxLength(StaffChanged.UserIdMaxLength);
        builder.Property(staff => staff.Name).HasMaxLength(Staff.NameMaximumLength);
        builder.Property(staff => staff.RowVersion).IsRowVersion();
        builder.HasIndex(staff => staff.RestaurantId);
        builder.HasOne<Restaurants.Restaurant>().WithMany().HasForeignKey(staff => staff.RestaurantId);
    }
}
