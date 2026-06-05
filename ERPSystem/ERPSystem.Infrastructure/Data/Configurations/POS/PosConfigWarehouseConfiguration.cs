using ERPSystem.Domain.POS.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.POS;

public class PosConfigWarehouseConfiguration : IEntityTypeConfiguration<PosConfigWarehouse>
{
    public void Configure(EntityTypeBuilder<PosConfigWarehouse> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => new { e.PosConfigId, e.WarehouseId }).IsUnique();

        builder.HasOne(e => e.PosConfig)
               .WithMany(e => e.Warehouses)
               .HasForeignKey(e => e.PosConfigId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Warehouse)
               .WithMany()
               .HasForeignKey(e => e.WarehouseId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
