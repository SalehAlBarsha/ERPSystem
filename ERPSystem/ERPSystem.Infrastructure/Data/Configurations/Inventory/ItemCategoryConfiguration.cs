using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class ItemCategoryConfiguration : IEntityTypeConfiguration<ItemCategory>
{
    public void Configure(EntityTypeBuilder<ItemCategory> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.Code).IsUnique();

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(e => e.NameEn).HasMaxLength(200);

        builder.HasOne(e => e.ParentCategory)
               .WithMany(e => e.SubCategories)
               .HasForeignKey(e => e.ParentCategoryId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
