using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.POS.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class PaymentMethodConfiguration : IEntityTypeConfiguration<PaymentMethod>
{
    public void Configure(EntityTypeBuilder<PaymentMethod> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.Code).IsUnique();

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(200);
        builder.Property(e => e.NameEn).HasMaxLength(200);

        builder.HasOne(e => e.Account)
               .WithMany()
               .HasForeignKey(e => e.AccountId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Bank)
               .WithMany()
               .HasForeignKey(e => e.BankId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Safe)
               .WithMany()
               .HasForeignKey(e => e.SafeId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
