using ERPSystem.Domain.Procurement.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Procurement;

public class ReceiptInspectionConfiguration : IEntityTypeConfiguration<ReceiptInspection>
{
    public void Configure(EntityTypeBuilder<ReceiptInspection> builder)
    {
        builder.HasKey(x => x.Id);
        
        builder.HasIndex(x => x.InspectionNumber).IsUnique();
        builder.Property(x => x.InspectionNumber).HasMaxLength(50).IsRequired();
        
        builder.Property(x => x.Notes).HasMaxLength(500);

        builder.HasOne(x => x.InspectorEmployee)
            .WithMany()
            .HasForeignKey(x => x.InspectorEmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Lines)
            .WithOne(x => x.ReceiptInspection)
            .HasForeignKey(x => x.ReceiptInspectionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ReceiptInspectionLineConfiguration : IEntityTypeConfiguration<ReceiptInspectionLine>
{
    public void Configure(EntityTypeBuilder<ReceiptInspectionLine> builder)
    {
        builder.HasKey(x => x.Id);
        
        builder.Property(x => x.InspectedQuantity).HasColumnType("decimal(18,4)");
        builder.Property(x => x.AcceptedQuantity).HasColumnType("decimal(18,4)");
        
        builder.Property(x => x.RejectionReason).HasMaxLength(250);

        builder.HasOne(x => x.Item)
            .WithMany()
            .HasForeignKey(x => x.ItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProcurementSettingsConfiguration : IEntityTypeConfiguration<ProcurementSettings>
{
    public void Configure(EntityTypeBuilder<ProcurementSettings> builder)
    {
        builder.HasKey(x => x.Id);
        
        builder.Property(x => x.PurchaseRequestPrefix).HasMaxLength(10).IsRequired();
        builder.Property(x => x.PurchaseOrderPrefix).HasMaxLength(10).IsRequired();
        builder.Property(x => x.GoodsReceiptPrefix).HasMaxLength(10).IsRequired();
        builder.Property(x => x.ReceiptInspectionPrefix).HasMaxLength(10).IsRequired();
        
        builder.Property(x => x.DefaultPurchaseOrderTerms).HasMaxLength(1000);
        
        // Seed default settings
        builder.HasData(new ProcurementSettings
        {
            Id = 1,
            PurchaseRequestPrefix = "PR-",
            PurchaseOrderPrefix = "PO-",
            GoodsReceiptPrefix = "GR-",
            ReceiptInspectionPrefix = "RI-",
            RequireApprovalForPurchaseRequest = true,
            RequireApprovalForPurchaseOrder = true,
            DefaultInspectionTiming = ERPSystem.Domain.Procurement.Enums.InspectionTiming.BeforeReceipt
        });
    }
}
