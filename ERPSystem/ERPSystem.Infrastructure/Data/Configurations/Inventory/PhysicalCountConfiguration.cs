using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class PhysicalCountConfiguration : IEntityTypeConfiguration<PhysicalCount>
{
    public void Configure(EntityTypeBuilder<PhysicalCount> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.CountNumber).IsUnique();

        builder.Property(e => e.CountNumber).IsRequired().HasMaxLength(50);
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.Property(e => e.Notes).HasMaxLength(1000);
        builder.Property(e => e.ApprovedBy).HasMaxLength(100);
        builder.Property(e => e.CreatedBy).HasMaxLength(100);
        builder.Property(e => e.UpdatedBy).HasMaxLength(100);

        builder.HasOne(e => e.Warehouse)
               .WithMany()
               .HasForeignKey(e => e.WarehouseId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.AdjustmentMovement)
               .WithMany()
               .HasForeignKey(e => e.AdjustmentMovementId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(e => e.Lines)
               .WithOne(l => l.PhysicalCount)
               .HasForeignKey(l => l.PhysicalCountId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
