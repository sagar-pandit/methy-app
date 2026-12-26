using Methi.Messaging.Contracts;
using Methi.Services.Ordering.StaffOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Methi.Services.Ordering.Data;

public class StaffCopyConfiguration : IEntityTypeConfiguration<StaffCopy>
{
    public void Configure(EntityTypeBuilder<StaffCopy> builder)
    {
        builder.ToTable("StaffCopy");
        builder.HasKey(staff => staff.UserId);
        builder.Property(staff => staff.UserId).HasMaxLength(StaffChanged.UserIdMaxLength);
    }
}
