using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class PTSessionConfiguration : IEntityTypeConfiguration<PTSession>
{
    public void Configure(EntityTypeBuilder<PTSession> builder)
    {
        builder.ToTable("PTSessions", "dbo", table =>
        {
            table.HasCheckConstraint("CK_PT_Dates", "EndAt > StartAt");
            table.HasCheckConstraint("CK_PT_Status", "Status IN ('Confirmed','Cancelled','InProgress','Completed','NoShow')");
            table.HasCheckConstraint("CK_PT_Cancel", "Status <> 'Cancelled' OR (CancelledAt IS NOT NULL AND CancelledBy IS NOT NULL AND CancellationReason IS NOT NULL)");
        });
        builder.HasKey(x => x.PTSessionId);
        builder.Property(x => x.PTSessionId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.PTNumber).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.MemberId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.CoachId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.MembershipId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.StartAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.EndAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.Status).HasColumnType("varchar(12)").IsRequired().HasDefaultValue("Confirmed");
        builder.Property(x => x.BookedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CancelledAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.CancelledBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.CancellationReason).HasColumnType("nvarchar(500)");
        builder.Property(x => x.Location).HasColumnType("nvarchar(150)");
        builder.Property(x => x.Notes).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.PTNumber, "UX_PT_Code").IsUnique();
        builder.HasIndex(x => new { x.CoachId, x.StartAt, x.EndAt, x.Status }, "IX_PT_CoachTime");
        builder.HasIndex(x => new { x.MemberId, x.StartAt, x.EndAt, x.Status }, "IX_PT_MemberTime");
        builder.HasOne<Member>().WithMany()
            .HasForeignKey(x => x.MemberId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_PT_Member");
        builder.HasOne<Employee>().WithMany()
            .HasForeignKey(x => x.CoachId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_PT_Coach");
        builder.HasOne<Membership>().WithMany()
            .HasForeignKey(x => x.MembershipId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_PT_Membership");
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.CancelledBy)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_PT_CancelledBy");
    }
}
