using ERPSystem.Domain.HR.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class PayrollConfiguration : IEntityTypeConfiguration<Payroll>
{
    public void Configure(EntityTypeBuilder<Payroll> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.PeriodName)
               .IsRequired()
               .HasMaxLength(50);

        builder.HasOne(x => x.FiscalPeriod)
               .WithMany()
               .HasForeignKey(x => x.FiscalPeriodId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.JournalEntry)
               .WithMany()
               .HasForeignKey(x => x.JournalEntryId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.Property(x => x.TotalBasicSalary).HasColumnType("decimal(18,4)");
        builder.Property(x => x.TotalAllowances).HasColumnType("decimal(18,4)");
        builder.Property(x => x.TotalDeductions).HasColumnType("decimal(18,4)");
        builder.Property(x => x.TotalNetSalary).HasColumnType("decimal(18,4)");

        // Cascade delete lines when payroll is deleted
        builder.HasMany(x => x.Lines)
               .WithOne(l => l.Payroll)
               .HasForeignKey(l => l.PayrollId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
