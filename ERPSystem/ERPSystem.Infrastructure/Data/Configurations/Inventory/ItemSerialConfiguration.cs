using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class ItemSerialConfiguration : IEntityTypeConfiguration<ItemSerial>
{
    public void Configure(EntityTypeBuilder<ItemSerial> builder)
    {
        builder.HasKey(e => e.Id);
        
        // Globally unique serial numbers
        builder.HasIndex(e => e.SerialNumber).IsUnique();

        builder.Property(e => e.SerialNumber).IsRequired().HasMaxLength(100);
        builder.Property(e => e.Cost).HasPrecision(18, 4);

        builder.HasOne(e => e.Item)
               .WithMany(i => i.Serials)
               .HasForeignKey(e => e.ItemId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Warehouse)
               .WithMany()
               .HasForeignKey(e => e.WarehouseId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.ItemBatch)
               .WithMany()
               .HasForeignKey(e => e.ItemBatchId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
