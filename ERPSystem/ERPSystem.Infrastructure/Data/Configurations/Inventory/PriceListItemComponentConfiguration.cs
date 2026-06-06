using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class PriceListItemComponentConfiguration : IEntityTypeConfiguration<PriceListItemComponent>
{
    public void Configure(EntityTypeBuilder<PriceListItemComponent> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Quantity).HasPrecision(18, 4);

        builder.HasOne(e => e.PriceListItem)
               .WithMany(e => e.Components)
               .HasForeignKey(e => e.PriceListItemId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.ComponentItem)
               .WithMany()
               .HasForeignKey(e => e.ComponentItemId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
