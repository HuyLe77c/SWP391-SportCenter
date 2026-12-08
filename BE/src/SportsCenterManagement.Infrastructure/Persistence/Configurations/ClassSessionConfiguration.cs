using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class ClassSessionConfiguration : IEntityTypeConfiguration<ClassSession>
{
    public void Configure(EntityTypeBuilder<ClassSession> builder)
    {
        builder.ToTable("ClassSessions", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Sessions_Dates", "EndAt > StartAt");
            table.HasCheckConstraint("CK_Sessions_Capacity", "Capacity > 0");
            table.HasCheckConstraint("CK_Sessions_Status", "Status IN ('Scheduled','Open','Full','InProgress','Completed','Cancelled')");
        });
        builder.HasKey(x => x.SessionId);
        builder.Property(x => x.SessionId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.ClassId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.RoomId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.StartAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.EndAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.Capacity).HasColumnType("int");
        builder.Property(x => x.Location).HasColumnType("nvarchar(150)");
        builder.Property(x => x.Status).HasColumnType("varchar(12)").IsRequired().HasDefaultValue("Scheduled");
        builder.Property(x => x.Notes).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.AttendanceLockedAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => new { x.StartAt, x.Status }, "IX_Sessions_Start").IncludeProperties(x => new { x.ClassId, x.Capacity });
        builder.HasIndex(x => new { x.ClassId, x.StartAt }, "IX_Sessions_Class");
        builder.HasIndex(x => new { x.RoomId, x.StartAt, x.EndAt }, "IX_Sessions_Room");
        builder.HasOne<SportClass>().WithMany()
            .HasForeignKey(x => x.ClassId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Sessions_Class");
        builder.HasOne<Room>().WithMany()
            .HasForeignKey(x => x.RoomId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Sessions_Room");
    }
}
