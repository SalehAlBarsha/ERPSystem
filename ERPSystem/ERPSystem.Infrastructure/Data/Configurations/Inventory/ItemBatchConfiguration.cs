using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class ItemBatchConfiguration : IEntityTypeConfiguration<ItemBatch>
{
    public void Configure(EntityTypeBuilder<ItemBatch> builder)
    {
        builder.HasKey(e => e.Id);
        
        // Compound index: unique batch number per item
        builder.HasIndex(e => new { e.ItemId, e.BatchNumber }).IsUnique();

        builder.Property(e => e.BatchNumber).IsRequired().HasMaxLength(100);

        builder.HasOne(e => e.Item)
               .WithMany(i => i.Batches)
               .HasForeignKey(e => e.ItemId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
