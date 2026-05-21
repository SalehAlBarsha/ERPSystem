using ERPSystem.Domain.HR.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> builder)
    {
        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.Employee)
               .WithMany()
               .HasForeignKey(x => x.EmployeeId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ApprovedBy)
               .WithMany()
               .HasForeignKey(x => x.ApprovedById)
               .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.Reason)
               .HasMaxLength(500)
               .IsRequired();

        builder.Property(x => x.Notes)
               .HasMaxLength(500);
    }
}
