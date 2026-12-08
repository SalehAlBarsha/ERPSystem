using ERPSystem.Domain.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> builder)
    {
        builder.HasKey(j => j.Id);

        builder.HasIndex(j => j.EntryNumber).IsUnique();
        builder.HasIndex(j => j.EntryDate);
        builder.HasIndex(j => new { j.Status, j.EntryDate });

        builder.Property(j => j.EntryNumber).IsRequired().HasMaxLength(50);
        builder.Property(j => j.Description).IsRequired().HasMaxLength(500);
        builder.Property(j => j.Reference).HasMaxLength(100);

        builder.Property(j => j.ExchangeRate).HasPrecision(18, 6);

        // Relationships
        builder.HasOne(j => j.FiscalPeriod)
               .WithMany(p => p.JournalEntries)
               .HasForeignKey(j => j.FiscalPeriodId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(j => j.Currency)
               .WithMany()
               .HasForeignKey(j => j.CurrencyId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
