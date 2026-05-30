using ERPSystem.Domain.Procurement.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Procurement;

public class PurchaseRequestConfiguration : IEntityTypeConfiguration<PurchaseRequest>
{
    public void Configure(EntityTypeBuilder<PurchaseRequest> builder)
    {
        builder.HasKey(x => x.Id);
        
        builder.HasIndex(x => x.RequestNumber).IsUnique();
        builder.Property(x => x.RequestNumber).HasMaxLength(50).IsRequired();
        
        builder.HasOne(x => x.Department)
            .WithMany()
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.Notes).HasMaxLength(500);

        builder.HasMany(x => x.Lines)
            .WithOne(x => x.PurchaseRequest)
            .HasForeignKey(x => x.PurchaseRequestId)
            .OnDelete(DeleteBehavior.Cascade);
            
        builder.HasMany(x => x.Quotations)
            .WithOne(x => x.PurchaseRequest)
            .HasForeignKey(x => x.PurchaseRequestId)
            .OnDelete(DeleteBehavior.Restrict);
            
        builder.HasMany(x => x.PurchaseOrders)
            .WithOne(x => x.PurchaseRequest)
            .HasForeignKey(x => x.PurchaseRequestId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class PurchaseRequestLineConfiguration : IEntityTypeConfiguration<PurchaseRequestLine>
{
    public void Configure(EntityTypeBuilder<PurchaseRequestLine> builder)
    {
        builder.HasKey(x => x.Id);
        
        builder.Property(x => x.Description).HasMaxLength(250);
        builder.Property(x => x.Quantity).HasColumnType("decimal(18,4)");

        builder.HasOne(x => x.Item)
            .WithMany()
            .HasForeignKey(x => x.ItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.UnitOfMeasure)
            .WithMany()
            .HasForeignKey(x => x.UnitOfMeasureId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
