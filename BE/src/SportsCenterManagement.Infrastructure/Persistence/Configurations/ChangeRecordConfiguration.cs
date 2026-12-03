using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class ChangeRecordConfiguration : IEntityTypeConfiguration<ChangeRecord>
{
    public void Configure(EntityTypeBuilder<ChangeRecord> builder)
    {
        builder.ToTable("ChangeHistory", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Audit_OldJson", "BeforeJson IS NULL OR ISJSON(BeforeJson) = 1");
            table.HasCheckConstraint("CK_Audit_NewJson", "AfterJson IS NULL OR ISJSON(AfterJson) = 1");
        });
        builder.HasKey(x => x.ChangeId);
        builder.Property(x => x.ChangeId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.UserId).HasColumnType("nvarchar(450)");
        builder.Property(x => x.Action).HasColumnType("nvarchar(100)").IsRequired();
        builder.Property(x => x.RecordType).HasColumnType("nvarchar(50)").IsRequired();
        builder.Property(x => x.RecordId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.BeforeJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.AfterJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.Reason).HasColumnType("nvarchar(500)");
        builder.Property(x => x.IpAddress).HasColumnType("varchar(45)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasIndex(x => new { x.RecordType, x.RecordId, x.CreatedAt }, "IX_Audit_Entity").IsDescending(false, false, true);
        builder.HasIndex(x => new { x.UserId, x.CreatedAt }, "IX_Audit_User").IsDescending(false, true);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Audit_User");
    }
}
