using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class PriceListConfiguration : IEntityTypeConfiguration<PriceList>
{
    public void Configure(EntityTypeBuilder<PriceList> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.Code).IsUnique();

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(e => e.NameEn).HasMaxLength(200);

        builder.Property(e => e.MarkupPercentage).HasPrecision(18, 4);
        builder.Property(e => e.DiscountPercentage).HasPrecision(18, 4);

        builder.HasOne(e => e.BasePriceList)
               .WithMany()
               .HasForeignKey(e => e.BasePriceListId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
