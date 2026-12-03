using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employees", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Employees_Status", "Status IN ('Active','Inactive','Terminated')");
            table.HasCheckConstraint("CK_Employees_Experience", "YearsOfExperience IS NULL OR YearsOfExperience >= 0");
        });
        builder.HasKey(x => x.EmployeeId);
        builder.Property(x => x.EmployeeId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.EmployeeNumber).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.UserId).HasColumnType("nvarchar(450)").IsRequired();
        builder.Property(x => x.FullName).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.PhoneNumber).HasColumnType("nvarchar(20)").IsRequired();
        builder.Property(x => x.Email).HasColumnType("nvarchar(256)").IsRequired();
        builder.Property(x => x.Position).HasColumnType("nvarchar(100)").IsRequired();
        builder.Property(x => x.HireDate).HasColumnType("date");
        builder.Property(x => x.Status).HasColumnType("varchar(12)").IsRequired().HasDefaultValue("Active");
        builder.Property(x => x.Biography).HasColumnType("nvarchar(max)");
        builder.Property(x => x.Specialization).HasColumnType("nvarchar(500)");
        builder.Property(x => x.YearsOfExperience).HasColumnType("int");
        builder.Property(x => x.Certification).HasColumnType("nvarchar(max)");
        builder.Property(x => x.IsPublic).HasColumnType("bit").HasDefaultValue(false).ValueGeneratedNever();
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.UpdatedAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.UpdatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.EmployeeNumber, "UX_Employees_Code").IsUnique();
        builder.HasIndex(x => x.UserId, "UX_Employees_User").IsUnique();
        builder.HasIndex(x => new { x.Status, x.Position }, "IX_Employees_Status");
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Employees_User");
    }
}
