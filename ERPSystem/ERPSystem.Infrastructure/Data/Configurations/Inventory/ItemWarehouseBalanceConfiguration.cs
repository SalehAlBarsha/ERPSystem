using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class ItemWarehouseBalanceConfiguration : IEntityTypeConfiguration<ItemWarehouseBalance>
{
    public void Configure(EntityTypeBuilder<ItemWarehouseBalance> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => new { e.ItemId, e.WarehouseId }).IsUnique();

        builder.Property(e => e.Quantity).HasPrecision(18, 4);
        builder.Property(e => e.ReservedQuantity).HasPrecision(18, 4);
        builder.Property(e => e.AverageCost).HasPrecision(18, 4);
        builder.Property(e => e.TotalValue).HasPrecision(18, 4);

        builder.HasOne(e => e.Item)
               .WithMany(i => i.WarehouseBalances)
               .HasForeignKey(e => e.ItemId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Warehouse)
               .WithMany()
               .HasForeignKey(e => e.WarehouseId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
