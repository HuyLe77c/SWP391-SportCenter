using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class RequestKeyRecordConfiguration : IEntityTypeConfiguration<RequestKeyRecord>
{
    public void Configure(EntityTypeBuilder<RequestKeyRecord> builder)
    {
        builder.ToTable("RequestKeys", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Idempotency_Status", "Status IN ('Processing','Completed','Failed')");
            table.HasCheckConstraint("CK_Idempotency_Expiry", "ExpiresAt > CreatedAt");
            table.HasCheckConstraint("CK_Idempotency_Response", "ResultJson IS NULL OR ISJSON(ResultJson) = 1");
        });
        builder.HasKey(x => x.RequestId);
        builder.Property(x => x.RequestId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.UserId).HasColumnType("nvarchar(450)").IsRequired();
        builder.Property(x => x.ApiPath).HasColumnType("nvarchar(200)").IsRequired();
        builder.Property(x => x.RequestKey).HasColumnType("nvarchar(100)").IsRequired();
        builder.Property(x => x.RequestHash).HasColumnType("char(64)").IsRequired();
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired().HasDefaultValue("Processing");
        builder.Property(x => x.ResultCode).HasColumnType("int");
        builder.Property(x => x.ResultJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.ExpiresAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => new { x.UserId, x.ApiPath, x.RequestKey }, "UX_Idempotency_Request").IsUnique();
        builder.HasIndex(x => x.ExpiresAt, "IX_Idempotency_Expiry");
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Idempotency_User");
    }
}
