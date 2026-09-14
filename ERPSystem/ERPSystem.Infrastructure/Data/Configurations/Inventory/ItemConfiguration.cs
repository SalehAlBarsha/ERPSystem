using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.ItemCode).IsUnique();

        builder.Property(e => e.ItemCode).IsRequired().HasMaxLength(50);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(e => e.NameEn).HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.Property(e => e.Barcode).HasMaxLength(100);

        builder.Property(e => e.ConversionFactor).HasPrecision(18, 4);
        builder.Property(e => e.MinStock).HasPrecision(18, 4);
        builder.Property(e => e.ReorderPoint).HasPrecision(18, 4);
        builder.Property(e => e.ReorderQuantity).HasPrecision(18, 4);
        builder.Property(e => e.MaxStock).HasPrecision(18, 4);
        builder.Property(e => e.CurrentCost).HasPrecision(18, 4);
        builder.Property(e => e.LastPurchaseCost).HasPrecision(18, 4);

        builder.HasOne(e => e.Category)
               .WithMany()
               .HasForeignKey(e => e.CategoryId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.PrimaryUOM)
               .WithMany()
               .HasForeignKey(e => e.PrimaryUOMId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.SecondaryUOM)
               .WithMany()
               .HasForeignKey(e => e.SecondaryUOMId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
