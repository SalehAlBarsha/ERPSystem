using ERPSystem.Domain.POS.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.POS;

public class PosConfigConfiguration : IEntityTypeConfiguration<PosConfig>
{
    public void Configure(EntityTypeBuilder<PosConfig> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.Code).IsUnique();

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(e => e.NameEn).HasMaxLength(200);

        builder.Property(e => e.TaxRate).HasPrecision(18, 4);
        builder.Property(e => e.CashDropThreshold).HasPrecision(18, 4);

        builder.Property(e => e.ReceiptHeader).HasMaxLength(500);
        builder.Property(e => e.ReceiptFooter).HasMaxLength(500);
        builder.Property(e => e.PrinterName).HasMaxLength(150);

        builder.HasOne(e => e.Branch)
               .WithMany()
               .HasForeignKey(e => e.BranchId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.DefaultWarehouse)
               .WithMany()
               .HasForeignKey(e => e.DefaultWarehouseId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.DefaultPriceList)
               .WithMany()
               .HasForeignKey(e => e.DefaultPriceListId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.CashPaymentMethod)
               .WithMany()
               .HasForeignKey(e => e.CashPaymentMethodId)
               .OnDelete(DeleteBehavior.Restrict);

        // Account navigation properties
        builder.HasOne(e => e.RevenueAccount)
               .WithMany()
               .HasForeignKey(e => e.RevenueAccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.CostOfGoodsAccount)
               .WithMany()
               .HasForeignKey(e => e.CostOfGoodsAccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.InventoryAccount)
               .WithMany()
               .HasForeignKey(e => e.InventoryAccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.TaxAccount)
               .WithMany()
               .HasForeignKey(e => e.TaxAccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.DiscountAccount)
               .WithMany()
               .HasForeignKey(e => e.DiscountAccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.CustomerReceivableAccount)
               .WithMany()
               .HasForeignKey(e => e.CustomerReceivableAccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.DefaultCustomer)
               .WithMany()
               .HasForeignKey(e => e.DefaultCustomerId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Safe)
               .WithMany()
               .HasForeignKey(e => e.SafeId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.CostCenter)
               .WithMany()
               .HasForeignKey(e => e.CostCenterId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
