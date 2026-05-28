using ERPSystem.Domain.Procurement.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Procurement;

public class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
    {
        builder.HasKey(x => x.Id);
        
        builder.HasIndex(x => x.OrderNumber).IsUnique();
        builder.Property(x => x.OrderNumber).HasMaxLength(50).IsRequired();
        
        builder.Property(x => x.PaymentTerms).HasMaxLength(250);
        builder.Property(x => x.Notes).HasMaxLength(500);

        builder.Property(x => x.TotalAmount).HasColumnType("decimal(18,4)");
        builder.Property(x => x.TaxAmount).HasColumnType("decimal(18,4)");

        builder.HasOne(x => x.Vendor)
            .WithMany()
            .HasForeignKey(x => x.VendorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.SupplierQuotation)
            .WithMany()
            .HasForeignKey(x => x.SupplierQuotationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Lines)
            .WithOne(x => x.PurchaseOrder)
            .HasForeignKey(x => x.PurchaseOrderId)
            .OnDelete(DeleteBehavior.Cascade);
            
        builder.HasMany(x => x.FollowUps)
            .WithOne(x => x.PurchaseOrder)
            .HasForeignKey(x => x.PurchaseOrderId)
            .OnDelete(DeleteBehavior.Restrict);
            
        builder.HasMany(x => x.GoodsReceipts)
            .WithOne(x => x.PurchaseOrder)
            .HasForeignKey(x => x.PurchaseOrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLine> builder)
    {
        builder.HasKey(x => x.Id);
        
        builder.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
        builder.Property(x => x.ReceivedQuantity).HasColumnType("decimal(18,4)");
        builder.Property(x => x.UnitPrice).HasColumnType("decimal(18,4)");

        builder.HasOne(x => x.Item)
            .WithMany()
            .HasForeignKey(x => x.ItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SupplierFollowUpConfiguration : IEntityTypeConfiguration<SupplierFollowUp>
{
    public void Configure(EntityTypeBuilder<SupplierFollowUp> builder)
    {
        builder.HasKey(x => x.Id);
        
        builder.Property(x => x.Notes).HasMaxLength(1000);

        builder.HasOne(x => x.Vendor)
            .WithMany()
            .HasForeignKey(x => x.VendorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
