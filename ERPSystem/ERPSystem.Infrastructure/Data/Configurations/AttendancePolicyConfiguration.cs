using ERPSystem.Domain.HR.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class AttendancePolicyConfiguration : IEntityTypeConfiguration<AttendancePolicy>
{
    public void Configure(EntityTypeBuilder<AttendancePolicy> builder)
    {
        builder.HasKey(a => a.Id);

        builder.Property(a => a.NameAr)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(a => a.NameEn)
            .HasMaxLength(100);

        builder.Property(a => a.StartTime1).IsRequired();
        builder.Property(a => a.EndTime1).IsRequired();
    }
}
