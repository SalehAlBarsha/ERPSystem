using ERPSystem.Domain.POS.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.POS;

public class PosSessionConfiguration : IEntityTypeConfiguration<PosSession>
{
    public void Configure(EntityTypeBuilder<PosSession> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.SessionNumber).IsUnique();

        builder.Property(e => e.SessionNumber).IsRequired().HasMaxLength(50);
        builder.Property(e => e.DifferenceNotes).HasMaxLength(500);

        builder.Property(e => e.OpeningBalance).HasPrecision(18, 4);
        builder.Property(e => e.ClosingBalance).HasPrecision(18, 4);
        builder.Property(e => e.ExpectedBalance).HasPrecision(18, 4);
        builder.Property(e => e.Difference).HasPrecision(18, 4);

        builder.HasOne(e => e.PosConfig)
               .WithMany(e => e.Sessions)
               .HasForeignKey(e => e.PosConfigId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.OpenedByUser)
               .WithMany()
               .HasForeignKey(e => e.OpenedByUserId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.ClosedByUser)
               .WithMany()
               .HasForeignKey(e => e.ClosedByUserId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.JournalEntry)
               .WithMany()
               .HasForeignKey(e => e.JournalEntryId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.CogsJournalEntry)
               .WithMany()
               .HasForeignKey(e => e.CogsJournalEntryId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
