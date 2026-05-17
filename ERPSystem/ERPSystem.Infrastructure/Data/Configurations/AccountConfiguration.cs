using ERPSystem.Domain.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.HasKey(a => a.Id);

        builder.HasIndex(a => a.AccountCode).IsUnique();

        builder.Property(a => a.AccountCode).IsRequired().HasMaxLength(50);
        builder.Property(a => a.AccountNameAr).IsRequired().HasMaxLength(200);
        builder.Property(a => a.AccountNameEn).HasMaxLength(200);

        builder.Property(a => a.OpeningBalance).HasPrecision(18, 4);

        // Self-referencing relationship for chart of accounts hierarchy
        builder.HasOne(a => a.ParentAccount)
               .WithMany(a => a.SubAccounts)
               .HasForeignKey(a => a.ParentAccountId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
