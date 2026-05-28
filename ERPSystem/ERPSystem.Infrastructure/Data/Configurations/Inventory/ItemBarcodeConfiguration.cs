using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class ItemBarcodeConfiguration : IEntityTypeConfiguration<ItemBarcode>
{
    public void Configure(EntityTypeBuilder<ItemBarcode> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.Barcode).IsUnique();

        builder.Property(e => e.Barcode).IsRequired().HasMaxLength(100);
        builder.Property(e => e.Description).HasMaxLength(250);

        builder.HasOne(e => e.Item)
               .WithMany(i => i.Barcodes)
               .HasForeignKey(e => e.ItemId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.UnitOfMeasure)
               .WithMany()
               .HasForeignKey(e => e.UnitOfMeasureId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
