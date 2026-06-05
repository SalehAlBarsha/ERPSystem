using ERPSystem.Domain.POS.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.POS;

public class PosCashMovementConfiguration : IEntityTypeConfiguration<PosCashMovement>
{
    public void Configure(EntityTypeBuilder<PosCashMovement> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Reason).IsRequired().HasMaxLength(250);
        builder.Property(e => e.Reference).HasMaxLength(100);
        builder.Property(e => e.Notes).HasMaxLength(250);

        builder.Property(e => e.Amount).HasPrecision(18, 4);

        builder.HasOne(e => e.Session)
               .WithMany(e => e.CashMovements)
               .HasForeignKey(e => e.SessionId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.PerformedByUser)
               .WithMany()
               .HasForeignKey(e => e.PerformedByUserId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
