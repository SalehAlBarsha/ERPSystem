using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class PhysicalCountLineConfiguration : IEntityTypeConfiguration<PhysicalCountLine>
{
    public void Configure(EntityTypeBuilder<PhysicalCountLine> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.SystemQuantity).HasPrecision(18, 4);
        builder.Property(e => e.CountedQuantity).HasPrecision(18, 4);
        builder.Property(e => e.UnitCost).HasPrecision(18, 4);
        builder.Property(e => e.Notes).HasMaxLength(500);

        builder.HasOne(e => e.Item)
               .WithMany()
               .HasForeignKey(e => e.ItemId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.ItemBatch)
               .WithMany()
               .HasForeignKey(e => e.ItemBatchId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
