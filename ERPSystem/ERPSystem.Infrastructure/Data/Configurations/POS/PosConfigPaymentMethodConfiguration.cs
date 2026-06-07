using ERPSystem.Domain.POS.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations.POS;

public class PosConfigPaymentMethodConfiguration : IEntityTypeConfiguration<PosConfigPaymentMethod>
{
    public void Configure(EntityTypeBuilder<PosConfigPaymentMethod> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => new { e.PosConfigId, e.PaymentMethodId }).IsUnique();

        builder.HasOne(e => e.PosConfig)
               .WithMany(e => e.PaymentMethods)
               .HasForeignKey(e => e.PosConfigId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.PaymentMethod)
               .WithMany()
               .HasForeignKey(e => e.PaymentMethodId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Bank)
               .WithMany()
               .HasForeignKey(e => e.BankId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
