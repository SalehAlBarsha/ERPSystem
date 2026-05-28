using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class ItemBatchBalanceConfiguration : IEntityTypeConfiguration<ItemBatchBalance>
{
    public void Configure(EntityTypeBuilder<ItemBatchBalance> builder)
    {
        builder.HasKey(e => e.Id);
        
        // Compound index: unique batch balance per warehouse
        builder.HasIndex(e => new { e.ItemBatchId, e.WarehouseId }).IsUnique();

        builder.Property(e => e.Quantity).HasPrecision(18, 4);
        builder.Property(e => e.ReservedQuantity).HasPrecision(18, 4);

        builder.HasOne(e => e.ItemBatch)
               .WithMany(b => b.Balances)
               .HasForeignKey(e => e.ItemBatchId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Warehouse)
               .WithMany()
               .HasForeignKey(e => e.WarehouseId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
