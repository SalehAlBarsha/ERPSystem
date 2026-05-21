using ERPSystem.Domain.HR.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class PayrollLineConfiguration : IEntityTypeConfiguration<PayrollLine>
{
    public void Configure(EntityTypeBuilder<PayrollLine> builder)
    {
        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.Employee)
               .WithMany()
               .HasForeignKey(x => x.EmployeeId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.BasicSalary).HasColumnType("decimal(18,4)");
        builder.Property(x => x.HousingAllowance).HasColumnType("decimal(18,4)");
        builder.Property(x => x.TransportationAllowance).HasColumnType("decimal(18,4)");
        builder.Property(x => x.OtherAllowances).HasColumnType("decimal(18,4)");
        builder.Property(x => x.AbsenceDeductions).HasColumnType("decimal(18,4)");
        builder.Property(x => x.OtherDeductions).HasColumnType("decimal(18,4)");
        builder.Property(x => x.NetSalary).HasColumnType("decimal(18,4)");

        builder.Property(x => x.Notes).HasMaxLength(500);
    }
}
