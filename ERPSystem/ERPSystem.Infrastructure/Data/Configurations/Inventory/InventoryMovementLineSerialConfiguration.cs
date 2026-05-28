using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class InventoryMovementLineSerialConfiguration : IEntityTypeConfiguration<InventoryMovementLineSerial>
{
    public void Configure(EntityTypeBuilder<InventoryMovementLineSerial> builder)
    {
        builder.HasKey(e => new { e.InventoryMovementLineId, e.ItemSerialId });

        builder.HasOne(e => e.InventoryMovementLine)
               .WithMany(l => l.SerialLinks)
               .HasForeignKey(e => e.InventoryMovementLineId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.ItemSerial)
               .WithMany()
               .HasForeignKey(e => e.ItemSerialId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
