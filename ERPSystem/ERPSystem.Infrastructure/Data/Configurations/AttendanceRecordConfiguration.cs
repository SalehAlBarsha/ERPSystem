using ERPSystem.Domain.HR.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.Employee)
               .WithMany()
               .HasForeignKey(x => x.EmployeeId)
               .OnDelete(DeleteBehavior.Restrict);

        // An employee should have only one attendance record per day
        builder.HasIndex(x => new { x.EmployeeId, x.Date }).IsUnique();

        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.CheckInDevice).HasMaxLength(100);
        builder.Property(x => x.CheckOutDevice).HasMaxLength(100);
        builder.Property(x => x.CheckInDevice2).HasMaxLength(100);
        builder.Property(x => x.CheckOutDevice2).HasMaxLength(100);
    }
}
