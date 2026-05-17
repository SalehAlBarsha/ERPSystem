using ERPSystem.Domain.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class CurrencyConfiguration : IEntityTypeConfiguration<Currency>
{
    public void Configure(EntityTypeBuilder<Currency> builder)
    {
        builder.HasKey(c => c.Id);

        builder.HasIndex(c => c.Code).IsUnique();

        builder.Property(c => c.Code).IsRequired().HasMaxLength(3);
        builder.Property(c => c.NameAr).IsRequired().HasMaxLength(50);
        builder.Property(c => c.NameEn).HasMaxLength(50);

        builder.Property(c => c.ExchangeRate).HasPrecision(18, 6);
    }
}
