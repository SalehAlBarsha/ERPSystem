using ERPSystem.Domain.POS.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.POS;

public class PosOrderLineConfiguration : IEntityTypeConfiguration<PosOrderLine>
{
    public void Configure(EntityTypeBuilder<PosOrderLine> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.ItemNameAr).IsRequired().HasMaxLength(200);
        builder.Property(e => e.ItemBarcode).HasMaxLength(100);
        builder.Property(e => e.Notes).HasMaxLength(250);

        builder.Property(e => e.Quantity).HasPrecision(18, 4);
        builder.Property(e => e.UnitPrice).HasPrecision(18, 4);
        builder.Property(e => e.UnitCost).HasPrecision(18, 4);
        builder.Property(e => e.DiscountPercentage).HasPrecision(18, 4);
        builder.Property(e => e.DiscountAmount).HasPrecision(18, 4);
        builder.Property(e => e.TaxAmount).HasPrecision(18, 4);
        builder.Property(e => e.LineTotal).HasPrecision(18, 4);
        builder.Property(e => e.ReturnedQuantity).HasPrecision(18, 4);

        builder.HasOne(e => e.Order)
               .WithMany(e => e.Lines)
               .HasForeignKey(e => e.OrderId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Item)
               .WithMany()
               .HasForeignKey(e => e.ItemId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.UnitOfMeasure)
               .WithMany()
               .HasForeignKey(e => e.UnitOfMeasureId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.OriginalLine)
               .WithMany()
               .HasForeignKey(e => e.OriginalLineId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
