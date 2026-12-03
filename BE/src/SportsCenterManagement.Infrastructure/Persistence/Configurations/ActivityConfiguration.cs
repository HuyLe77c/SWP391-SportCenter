using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        builder.ToTable("Activities", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Catalog_Type", "ActivityType IN ('Sport','Exercise')");
        });
        builder.HasKey(x => x.ActivityId);
        builder.Property(x => x.ActivityId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.ActivityType).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.Code).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.Name).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.Description).HasColumnType("nvarchar(2000)");
        builder.Property(x => x.Instructions).HasColumnType("nvarchar(max)");
        builder.Property(x => x.IsActive).HasColumnType("bit").HasDefaultValue(true).ValueGeneratedNever();
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)");
        builder.HasIndex(x => new { x.ActivityType, x.Code }, "UX_Catalog_TypeCode").IsUnique();
        builder.HasIndex(x => new { x.ActivityType, x.IsActive, x.Name }, "IX_Catalog_Public");
    }
}
