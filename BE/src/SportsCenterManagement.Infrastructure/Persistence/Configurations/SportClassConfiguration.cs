using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class SportClassConfiguration : IEntityTypeConfiguration<SportClass>
{
    public void Configure(EntityTypeBuilder<SportClass> builder)
    {
        builder.ToTable("Classes", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Classes_Capacity", "MaxMembers > 0");
            table.HasCheckConstraint("CK_Classes_Duration", "DurationMinutes > 0");
            table.HasCheckConstraint("CK_Classes_RegistrationType", "RegistrationType IN ('SingleSession','FullCourse','Both')");
            table.HasCheckConstraint("CK_Classes_Status", "Status IN ('Draft','Published','Paused','Archived')");
        });
        builder.HasKey(x => x.ClassId);
        builder.Property(x => x.ClassId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.ClassNumber).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.SportId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.ClassName).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.Description).HasColumnType("nvarchar(2000)");
        builder.Property(x => x.Level).HasColumnType("nvarchar(50)");
        builder.Property(x => x.RegistrationType).HasColumnType("varchar(16)").IsRequired().HasDefaultValue(RegistrationTypes.Both);
        builder.Property(x => x.MaxMembers).HasColumnType("int");
        builder.Property(x => x.DurationMinutes).HasColumnType("int");
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired().HasDefaultValue("Draft");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.ClassNumber, "UX_Classes_Code").IsUnique();
        builder.HasIndex(x => new { x.SportId, x.Status }, "IX_Classes_SportStatus");
        builder.HasOne<Activity>().WithMany()
            .HasForeignKey(x => x.SportId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Classes_Sport");
    }
}
