using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class ClassCoachConfiguration : IEntityTypeConfiguration<ClassCoach>
{
    public void Configure(EntityTypeBuilder<ClassCoach> builder)
    {
        builder.ToTable("ClassCoaches", "dbo");
        builder.HasKey(x => x.ClassCoachId);
        builder.Property(x => x.ClassCoachId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.SessionId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.CoachId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.AssignedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.AssignedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.EndedAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.EndReason).HasColumnType("nvarchar(500)");
        builder.HasIndex(x => new { x.SessionId, x.CoachId }, "UX_Assignments_Current").IsUnique().HasFilter("EndedAt IS NULL");
        builder.HasIndex(x => new { x.CoachId, x.EndedAt, x.SessionId }, "IX_Assignments_Coach");
        builder.HasOne<ClassSession>().WithMany()
            .HasForeignKey(x => x.SessionId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Assignments_Session");
        builder.HasOne<Employee>().WithMany()
            .HasForeignKey(x => x.CoachId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Assignments_Coach");
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.AssignedBy)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Assignments_Actor");
    }
}
