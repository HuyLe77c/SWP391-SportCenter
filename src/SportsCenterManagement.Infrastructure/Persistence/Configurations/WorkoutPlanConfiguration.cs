using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class WorkoutPlanConfiguration : IEntityTypeConfiguration<WorkoutPlan>
{
    public void Configure(EntityTypeBuilder<WorkoutPlan> builder)
    {
        builder.ToTable("WorkoutPlans", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Workout_Dates", "EndDate IS NULL OR EndDate >= StartDate");
            table.HasCheckConstraint("CK_Workout_Status", "Status IN ('Draft','Active','Completed','Archived')");
            table.HasCheckConstraint("CK_Workout_Json", "ISJSON(ExercisesAndResultsJson) = 1");
        });
        builder.HasKey(x => x.WorkoutPlanId);
        builder.Property(x => x.WorkoutPlanId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.MemberId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.CoachId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.Name).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.Goal).HasColumnType("nvarchar(500)");
        builder.Property(x => x.StartDate).HasColumnType("date");
        builder.Property(x => x.EndDate).HasColumnType("date");
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired().HasDefaultValue("Draft");
        builder.Property(x => x.ExercisesAndResultsJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.VisibleToMember).HasColumnType("bit").HasDefaultValue(false).ValueGeneratedNever();
        builder.Property(x => x.Notes).HasColumnType("nvarchar(2000)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.UpdatedAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => new { x.MemberId, x.Status, x.StartDate }, "IX_Workout_Member");
        builder.HasIndex(x => new { x.CoachId, x.Status }, "IX_Workout_Coach");
        builder.HasOne<Member>().WithMany()
            .HasForeignKey(x => x.MemberId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Workout_Member");
        builder.HasOne<Employee>().WithMany()
            .HasForeignKey(x => x.CoachId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Workout_Coach");
    }
}
