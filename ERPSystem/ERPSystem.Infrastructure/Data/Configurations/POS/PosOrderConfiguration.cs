using ERPSystem.Domain.POS.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.POS;

public class PosOrderConfiguration : IEntityTypeConfiguration<PosOrder>
{
    public void Configure(EntityTypeBuilder<PosOrder> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.OrderNumber).IsUnique();
        builder.HasIndex(e => e.LocalId);

        builder.Property(e => e.OrderNumber).IsRequired().HasMaxLength(50);
        builder.Property(e => e.LocalId).HasMaxLength(50);
        builder.Property(e => e.Notes).HasMaxLength(500);

        builder.Property(e => e.SubTotal).HasPrecision(18, 4);
        builder.Property(e => e.DiscountAmount).HasPrecision(18, 4);
        builder.Property(e => e.DiscountPercentage).HasPrecision(18, 4);
        builder.Property(e => e.TaxableAmount).HasPrecision(18, 4);
        builder.Property(e => e.TaxAmount).HasPrecision(18, 4);
        builder.Property(e => e.TotalAmount).HasPrecision(18, 4);
        builder.Property(e => e.PaidAmount).HasPrecision(18, 4);
        builder.Property(e => e.ChangeAmount).HasPrecision(18, 4);
        builder.Property(e => e.RemainingAmount).HasPrecision(18, 4);

        builder.HasOne(e => e.Session)
               .WithMany(e => e.Orders)
               .HasForeignKey(e => e.SessionId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Warehouse)
               .WithMany()
               .HasForeignKey(e => e.WarehouseId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Customer)
               .WithMany()
               .HasForeignKey(e => e.CustomerId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.OriginalOrder)
               .WithMany(e => e.RefundOrders)
               .HasForeignKey(e => e.OriginalOrderId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
