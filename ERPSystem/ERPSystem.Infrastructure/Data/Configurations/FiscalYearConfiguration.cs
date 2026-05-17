using ERPSystem.Domain.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class FiscalYearConfiguration : IEntityTypeConfiguration<FiscalYear>
{
    public void Configure(EntityTypeBuilder<FiscalYear> builder)
    {
        builder.HasKey(y => y.Id);

        builder.HasIndex(y => y.YearName).IsUnique();

        builder.Property(y => y.YearName).IsRequired().HasMaxLength(50);
    }
}
