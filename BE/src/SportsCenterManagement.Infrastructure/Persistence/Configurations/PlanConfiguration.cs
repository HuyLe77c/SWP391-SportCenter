using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.ToTable("Plans", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Plans_Priority", "Priority >= 1");
            table.HasCheckConstraint("CK_Plans_Price", "Price >= 0");
            table.HasCheckConstraint("CK_Plans_Duration", "DurationValue > 0 AND DurationUnit IN ('Day','Month','Year')");
            table.HasCheckConstraint("CK_Plans_Dates", "EffectiveTo IS NULL OR EffectiveFrom IS NULL OR EffectiveTo > EffectiveFrom");
            table.HasCheckConstraint("CK_Plans_BenefitsJson", "ISJSON(BenefitsJson) = 1");
        });
        builder.HasKey(x => x.PlanId);
        builder.Property(x => x.PlanId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.Code).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.Name).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.Description).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.Price).HasColumnType("decimal(18,2)");
        builder.Property(x => x.Priority).HasDefaultValue(1);
        builder.Property(x => x.DurationValue).HasColumnType("int");
        builder.Property(x => x.DurationUnit).HasColumnType("varchar(5)").IsRequired();
        builder.Property(x => x.BenefitsJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.IsActive).HasColumnType("bit").HasDefaultValue(true).ValueGeneratedNever();
        builder.Property(x => x.EffectiveFrom).HasColumnType("datetime2(3)");
        builder.Property(x => x.EffectiveTo).HasColumnType("datetime2(3)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.UpdatedAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.UpdatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.Code, "UX_Plans_Code").IsUnique();
    }
}
