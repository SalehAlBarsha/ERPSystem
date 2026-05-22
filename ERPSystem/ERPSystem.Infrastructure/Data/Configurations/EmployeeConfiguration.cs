using ERPSystem.Domain.HR.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.EmployeeNumber).IsUnique();
        builder.Property(e => e.EmployeeNumber).IsRequired().HasMaxLength(50);

        builder.Property(e => e.FirstNameAr).IsRequired().HasMaxLength(100);
        builder.Property(e => e.LastNameAr).IsRequired().HasMaxLength(100);
        builder.Property(e => e.FirstNameEn).HasMaxLength(100);
        builder.Property(e => e.LastNameEn).HasMaxLength(100);

        // Relationship to Department
        builder.HasOne(e => e.Department)
               .WithMany(d => d.Employees)
               .HasForeignKey(e => e.DepartmentId)
               .OnDelete(DeleteBehavior.Restrict);

        // Relationship to Position
        builder.HasOne(e => e.Position)
               .WithMany(p => p.Employees)
               .HasForeignKey(e => e.PositionId)
               .OnDelete(DeleteBehavior.Restrict);

        // Relationship to Cost Center
        builder.HasOne(e => e.CostCenter)
               .WithMany()
               .HasForeignKey(e => e.CostCenterId)
               .OnDelete(DeleteBehavior.Restrict);

        // Relationship to Attendance Policy
        builder.HasOne(e => e.AttendancePolicy)
               .WithMany()
               .HasForeignKey(e => e.AttendancePolicyId)
               .OnDelete(DeleteBehavior.SetNull);

        // Optional relationship to AppUser
        // Make UserId unique so a user cannot be assigned to multiple employees
        builder.HasIndex(e => e.UserId).IsUnique().HasFilter("[UserId] IS NOT NULL");
        builder.HasOne(e => e.User)
               .WithMany()
               .HasForeignKey(e => e.UserId)
               .OnDelete(DeleteBehavior.SetNull);

        // Contract Details Configuration
        builder.Property(e => e.ContractNumber).HasMaxLength(100);
        builder.Property(e => e.ContractType).HasMaxLength(50);

        // Financial Details Configuration
        builder.Property(e => e.BasicSalary).HasColumnType("decimal(18,4)");
        builder.Property(e => e.HousingAllowance).HasColumnType("decimal(18,4)");
        builder.Property(e => e.TransportationAllowance).HasColumnType("decimal(18,4)");
        builder.Property(e => e.OtherAllowances).HasColumnType("decimal(18,4)");

        // Bank Details Configuration
        builder.Property(e => e.BankName).HasMaxLength(100);
        builder.Property(e => e.BankAccountNumber).HasMaxLength(100);
        builder.Property(e => e.IBAN).HasMaxLength(100);
    }
}
