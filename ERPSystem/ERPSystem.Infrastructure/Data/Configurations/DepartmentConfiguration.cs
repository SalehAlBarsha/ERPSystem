using ERPSystem.Domain.HR.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERPSystem.Infrastructure.Data.Configurations;

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.HasKey(d => d.Id);

        builder.HasIndex(d => d.Code).IsUnique();
        builder.Property(d => d.Code).IsRequired().HasMaxLength(50);

        builder.Property(d => d.NameAr).IsRequired().HasMaxLength(150);
        builder.Property(d => d.NameEn).HasMaxLength(150);

        // Hierarchical self-referencing relationship
        builder.HasOne(d => d.ParentDepartment)
               .WithMany(d => d.ChildDepartments)
               .HasForeignKey(d => d.ParentDepartmentId)
               .OnDelete(DeleteBehavior.Restrict);

        // Manager relationship (an Employee can be a manager of a department)
        builder.HasOne(d => d.Manager)
               .WithMany()
               .HasForeignKey(d => d.ManagerId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
