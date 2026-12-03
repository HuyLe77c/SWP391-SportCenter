using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> builder)
    {
        builder.ToTable("Members", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Members_Status", "Status IN ('Active','Inactive','Blocked')");
            table.HasCheckConstraint("CK_Members_Name", "LEN(TRIM(FullName)) > 0");
            table.HasCheckConstraint("CK_Members_Phone", "LEN(TRIM(PhoneNumber)) > 0");
        });
        builder.HasKey(x => x.MemberId);
        builder.Property(x => x.MemberId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.MemberNumber).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.UserId).HasColumnType("nvarchar(450)");
        builder.Property(x => x.FullName).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.DateOfBirth).HasColumnType("date");
        builder.Property(x => x.Gender).HasColumnType("nvarchar(20)");
        builder.Property(x => x.Email).HasColumnType("nvarchar(256)");
        builder.Property(x => x.PhoneNumber).HasColumnType("nvarchar(20)").IsRequired();
        builder.Property(x => x.Address).HasColumnType("nvarchar(500)");
        builder.Property(x => x.EmergencyContactName).HasColumnType("nvarchar(150)");
        builder.Property(x => x.EmergencyContactPhone).HasColumnType("nvarchar(20)");
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired().HasDefaultValue("Active");
        builder.Property(x => x.Notes).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.UpdatedAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.UpdatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.MemberNumber, "UX_Members_Code").IsUnique();
        builder.HasIndex(x => x.UserId, "UX_Members_User").IsUnique().HasFilter("UserId IS NOT NULL");
        builder.HasIndex(x => new { x.Status, x.FullName, x.MemberId }, "IX_Members_Search");
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Members_User");
    }
}
