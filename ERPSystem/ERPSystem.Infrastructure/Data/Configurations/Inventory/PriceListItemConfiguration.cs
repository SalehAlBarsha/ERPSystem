using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class PriceListItemConfiguration : IEntityTypeConfiguration<PriceListItem>
{
    public void Configure(EntityTypeBuilder<PriceListItem> builder)
    {
        builder.HasKey(e => e.Id);
        
        // Composite unique index
        builder.HasIndex(e => new { e.PriceListId, e.ItemId }).IsUnique();

        builder.Property(e => e.UnitPrice).HasPrecision(18, 4);
        builder.Property(e => e.MinQuantity).HasPrecision(18, 4);
        builder.Property(e => e.MaxDiscount).HasPrecision(18, 4);

        builder.HasOne(e => e.PriceList)
               .WithMany(e => e.Items)
               .HasForeignKey(e => e.PriceListId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Item)
               .WithMany()
               .HasForeignKey(e => e.ItemId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
