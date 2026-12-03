using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class WorkoutResultConfiguration : IEntityTypeConfiguration<WorkoutResult>
{
    public void Configure(EntityTypeBuilder<WorkoutResult> builder)
    {
        builder.ToTable("WorkoutResults", "dbo");
        builder.HasKey(x => x.WorkoutResultId);
        builder.Property(x => x.WorkoutResultId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.MemberId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.WorkoutPlanId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.WorkoutPlanItemId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.PTSessionId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.PerformedAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.Status).HasColumnType("varchar(20)");
        builder.Property(x => x.ActualWeight).HasColumnType("decimal(18,2)");
        builder.Property(x => x.Notes).HasColumnType("nvarchar(2000)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasOne<Member>().WithMany()
            .HasForeignKey(x => x.MemberId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_WorkoutResult_Member");
        builder.HasOne<WorkoutPlan>().WithMany()
            .HasForeignKey(x => x.WorkoutPlanId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_WorkoutResult_WorkoutPlan");
    }
}