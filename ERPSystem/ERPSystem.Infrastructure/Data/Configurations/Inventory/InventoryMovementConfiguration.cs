using ERPSystem.Domain.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.Inventory;

public class InventoryMovementConfiguration : IEntityTypeConfiguration<InventoryMovement>
{
    public void Configure(EntityTypeBuilder<InventoryMovement> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.MovementNumber).IsUnique();

        builder.Property(e => e.MovementNumber).IsRequired().HasMaxLength(50);
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.Property(e => e.Reference).HasMaxLength(200);
        builder.Property(e => e.BinLocation).HasMaxLength(100);
        builder.Property(e => e.DestinationBinLocation).HasMaxLength(100);
        builder.Property(e => e.ApprovedBy).HasMaxLength(100);
        builder.Property(e => e.RejectedBy).HasMaxLength(100);
        builder.Property(e => e.RejectionReason).HasMaxLength(500);

        builder.HasOne(e => e.Warehouse)
               .WithMany()
               .HasForeignKey(e => e.WarehouseId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.DestinationWarehouse)
               .WithMany()
               .HasForeignKey(e => e.DestinationWarehouseId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Vendor)
               .WithMany()
               .HasForeignKey(e => e.VendorId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Customer)
               .WithMany()
               .HasForeignKey(e => e.CustomerId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.JournalEntry)
               .WithMany()
               .HasForeignKey(e => e.JournalEntryId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(e => e.CostCenter)
               .WithMany()
               .HasForeignKey(e => e.CostCenterId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
