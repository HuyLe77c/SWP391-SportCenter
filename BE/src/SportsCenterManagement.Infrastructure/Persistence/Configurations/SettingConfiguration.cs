using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class SettingConfiguration : IEntityTypeConfiguration<Setting>
{
    public void Configure(EntityTypeBuilder<Setting> builder)
    {
        builder.ToTable("Settings", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Settings_Json", "ISJSON(ValueJson) = 1");
        });
        builder.HasKey(x => x.Name);
        builder.Property(x => x.Name).HasColumnType("nvarchar(100)").IsRequired();
        builder.Property(x => x.ValueJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.UpdatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.UpdatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.UpdatedBy)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Settings_User");
    }
}
