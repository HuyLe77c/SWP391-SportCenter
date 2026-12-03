using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class AttendanceConfiguration : IEntityTypeConfiguration<Attendance>
{
    public void Configure(EntityTypeBuilder<Attendance> builder)
    {
        builder.ToTable("Attendances", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Attendance_OneSource", "(BookingId IS NOT NULL AND PTSessionId IS NULL) OR (BookingId IS NULL AND PTSessionId IS NOT NULL)");
            table.HasCheckConstraint("CK_Attendance_Status", "Status IN ('Present','Absent','Late','Excused','NoShow')");
            table.HasCheckConstraint("CK_Attendance_Checkout", "CheckOutAt IS NULL OR (CheckInAt IS NOT NULL AND CheckOutAt >= CheckInAt)");
        });
        builder.HasKey(x => x.AttendanceId);
        builder.Property(x => x.AttendanceId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.MemberId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.BookingId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.PTSessionId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.Status).HasColumnType("varchar(8)").IsRequired();
        builder.Property(x => x.CheckInAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.CheckOutAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.RecordedBy).HasColumnType("nvarchar(450)").IsRequired();
        builder.Property(x => x.RecordedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.Notes).HasColumnType("nvarchar(500)");
        builder.Property(x => x.IsLocked).HasColumnType("bit").HasDefaultValue(false).ValueGeneratedNever();
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.BookingId, "UX_Attendance_Booking").IsUnique().HasFilter("BookingId IS NOT NULL");
        builder.HasIndex(x => x.PTSessionId, "UX_Attendance_PT").IsUnique().HasFilter("PTSessionId IS NOT NULL");
        builder.HasIndex(x => new { x.MemberId, x.RecordedAt }, "IX_Attendance_Member").IsDescending(false, true);
        builder.HasOne<Member>().WithMany()
            .HasForeignKey(x => x.MemberId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Attendance_Member");
        builder.HasOne<Booking>().WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Attendance_Booking");
        builder.HasOne<PTSession>().WithMany()
            .HasForeignKey(x => x.PTSessionId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Attendance_PT");
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.RecordedBy)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Attendance_Recorder");
    }
}
