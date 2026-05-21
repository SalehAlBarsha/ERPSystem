using ERPSystem.Domain.HR.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class PositionConfiguration : IEntityTypeConfiguration<Position>
{
    public void Configure(EntityTypeBuilder<Position> builder)
    {
        builder.HasKey(p => p.Id);

        builder.HasIndex(p => p.Code).IsUnique();
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);

        builder.Property(p => p.TitleAr).IsRequired().HasMaxLength(150);
        builder.Property(p => p.TitleEn).HasMaxLength(150);

        // Optional relationship to Department
        builder.HasOne(p => p.Department)
               .WithMany()
               .HasForeignKey(p => p.DepartmentId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
