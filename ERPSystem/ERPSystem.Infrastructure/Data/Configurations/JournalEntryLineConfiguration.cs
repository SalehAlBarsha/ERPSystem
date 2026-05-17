using ERPSystem.Domain.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class JournalEntryLineConfiguration : IEntityTypeConfiguration<JournalEntryLine>
{
    public void Configure(EntityTypeBuilder<JournalEntryLine> builder)
    {
        builder.HasKey(jl => jl.Id);

        builder.Property(jl => jl.DebitAmount).HasPrecision(18, 4);
        builder.Property(jl => jl.CreditAmount).HasPrecision(18, 4);
        builder.Property(jl => jl.BaseDebitAmount).HasPrecision(18, 4);
        builder.Property(jl => jl.BaseCreditAmount).HasPrecision(18, 4);
        
        builder.Property(jl => jl.Description).HasMaxLength(500);

        // Relationships
        builder.HasOne(jl => jl.JournalEntry)
               .WithMany(j => j.Lines)
               .HasForeignKey(jl => jl.JournalEntryId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(jl => jl.Account)
               .WithMany(a => a.JournalEntryLines)
               .HasForeignKey(jl => jl.AccountId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
