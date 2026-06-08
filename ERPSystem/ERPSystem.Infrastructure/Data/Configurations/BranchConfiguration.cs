using ERPSystem.Domain.System.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.HasKey(b => b.Id);

        builder.HasIndex(b => b.Code).IsUnique();

        builder.Property(b => b.Code).IsRequired().HasMaxLength(50);
        builder.Property(b => b.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(b => b.NameEn).HasMaxLength(200);

        // روابط الحسابات التوجيهية مع الفرع
        builder.HasOne(b => b.CostCenter)
               .WithMany()
               .HasForeignKey(b => b.CostCenterId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.RevenueAccount)
               .WithMany()
               .HasForeignKey(b => b.RevenueAccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.CostOfGoodsAccount)
               .WithMany()
               .HasForeignKey(b => b.CostOfGoodsAccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.InventoryAccount)
               .WithMany()
               .HasForeignKey(b => b.InventoryAccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.TaxAccount)
               .WithMany()
               .HasForeignKey(b => b.TaxAccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.DiscountAccount)
               .WithMany()
               .HasForeignKey(b => b.DiscountAccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.CustomerReceivableAccount)
               .WithMany()
               .HasForeignKey(b => b.CustomerReceivableAccountId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
