using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class ItemComponentConfiguration : IEntityTypeConfiguration<ItemComponent>
{
    public void Configure(EntityTypeBuilder<ItemComponent> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Quantity).HasPrecision(18, 4);

        builder.HasOne(e => e.ParentItem)
               .WithMany(e => e.Components)
               .HasForeignKey(e => e.ParentItemId)
               .OnDelete(DeleteBehavior.Cascade); // حذف المكونات تلقائياً عند حذف الصنف الأب

        builder.HasOne(e => e.ComponentItem)
               .WithMany()
               .HasForeignKey(e => e.ComponentItemId)
               .OnDelete(DeleteBehavior.Restrict); // منع حذف صنف فرعي إذا كان مستخدماً كمكون لصنف أب
    }
}
