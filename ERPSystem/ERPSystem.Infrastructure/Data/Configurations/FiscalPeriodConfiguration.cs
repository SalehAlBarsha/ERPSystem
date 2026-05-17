using ERPSystem.Domain.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class FiscalPeriodConfiguration : IEntityTypeConfiguration<FiscalPeriod>
{
    public void Configure(EntityTypeBuilder<FiscalPeriod> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.PeriodName).IsRequired().HasMaxLength(50);

        builder.HasOne(p => p.FiscalYear)
               .WithMany(y => y.Periods)
               .HasForeignKey(p => p.FiscalYearId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
