using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Bookings_Status", "Status IN ('Confirmed','Cancelled')");
            table.HasCheckConstraint("CK_Bookings_Cancel", "Status <> 'Cancelled' OR (CancelledAt IS NOT NULL AND CancelledBy IS NOT NULL AND CancellationReason IS NOT NULL)");
        });
        builder.HasKey(x => x.BookingId);
        builder.Property(x => x.BookingId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.BookingNumber).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.SessionId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.MemberId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.MembershipId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired().HasDefaultValue("Confirmed");
        builder.Property(x => x.BookedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CancelledAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.CancelledBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.CancellationReason).HasColumnType("nvarchar(500)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.BookingNumber, "UX_Bookings_Code").IsUnique();
        builder.HasIndex(x => new { x.MemberId, x.SessionId }, "UX_Bookings_Confirmed").IsUnique().HasFilter("Status = 'Confirmed'");
        builder.HasIndex(x => new { x.SessionId, x.Status }, "IX_Bookings_Capacity");
        builder.HasIndex(x => new { x.MemberId, x.BookedAt }, "IX_Bookings_Member").IsDescending(false, true);
        builder.HasOne<ClassSession>().WithMany()
            .HasForeignKey(x => x.SessionId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Bookings_Session");
        builder.HasOne<Member>().WithMany()
            .HasForeignKey(x => x.MemberId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Bookings_Member");
        builder.HasOne<Membership>().WithMany()
            .HasForeignKey(x => x.MembershipId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Bookings_Membership");
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.CancelledBy)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Bookings_CancelledBy");
    }
}
