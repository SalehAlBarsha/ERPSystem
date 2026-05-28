using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class InventoryMovementLineConfiguration : IEntityTypeConfiguration<InventoryMovementLine>
{
    public void Configure(EntityTypeBuilder<InventoryMovementLine> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Quantity).HasPrecision(18, 4);
        builder.Property(e => e.UnitCost).HasPrecision(18, 4);
        builder.Property(e => e.TotalCost).HasPrecision(18, 4);
        builder.Property(e => e.BinLocation).HasMaxLength(100);
        builder.Property(e => e.Notes).HasMaxLength(500);

        builder.HasOne(e => e.InventoryMovement)
               .WithMany(m => m.Lines)
               .HasForeignKey(e => e.InventoryMovementId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Item)
               .WithMany()
               .HasForeignKey(e => e.ItemId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
