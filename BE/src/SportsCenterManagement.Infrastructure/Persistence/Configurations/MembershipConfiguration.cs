using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class MembershipConfiguration : IEntityTypeConfiguration<Membership>
{
    public void Configure(EntityTypeBuilder<Membership> builder)
    {
        builder.ToTable("Memberships", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Memberships_Dates", "EndAt > StartAt");
            table.HasCheckConstraint("CK_Memberships_Price", "PriceAtPurchase >= 0");
            table.HasCheckConstraint("CK_Memberships_Status", "Status IN ('Scheduled','Active','Suspended','Expired','Cancelled')");
            table.HasCheckConstraint("CK_Memberships_Benefits", "ISJSON(BenefitsAtPurchaseJson) = 1");
            table.HasCheckConstraint("CK_Memberships_Pause", "(PauseStartAt IS NULL AND PauseEndAt IS NULL AND PauseReason IS NULL AND PauseApprovedBy IS NULL AND PauseApprovedAt IS NULL) OR (PauseStartAt IS NOT NULL AND PauseEndAt IS NOT NULL AND PauseReason IS NOT NULL AND PauseApprovedBy IS NOT NULL AND PauseApprovedAt IS NOT NULL AND PauseEndAt > PauseStartAt AND PauseEndAt <= DATEADD(DAY, 30, PauseStartAt))");
        });
        builder.HasKey(x => x.MembershipId);
        builder.Property(x => x.MembershipId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.MembershipNumber).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.MemberId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.PlanId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.PaymentId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.RenewedFromId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.PlanNameAtPurchase).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.PriceAtPurchase).HasColumnType("decimal(18,2)");
        builder.Property(x => x.BenefitsAtPurchaseJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.StartAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.EndAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.PauseStartAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.PauseEndAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.PauseReason).HasColumnType("nvarchar(500)");
        builder.Property(x => x.PauseApprovedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.PauseApprovedAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.CancelledAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.CancellationReason).HasColumnType("nvarchar(500)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.MembershipNumber, "UX_Memberships_Code").IsUnique();
        builder.HasIndex(x => x.PaymentId, "UX_Memberships_Payment").IsUnique();
        builder.HasIndex(x => x.MemberId, "UX_Memberships_Current").IsUnique().HasFilter("Status IN ('Active','Suspended')");
        builder.HasIndex(x => new { x.MemberId, x.StartAt, x.EndAt }, "IX_Memberships_MemberDate");
        builder.HasIndex(x => new { x.Status, x.EndAt }, "IX_Memberships_Expiration");
        builder.HasOne<Member>().WithMany()
            .HasForeignKey(x => x.MemberId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Memberships_Member");
        builder.HasOne<Plan>().WithMany()
            .HasForeignKey(x => x.PlanId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Memberships_Plan");
        builder.HasOne<Payment>().WithMany()
            .HasForeignKey(x => x.PaymentId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Memberships_Payment");
        builder.HasOne<Membership>().WithMany()
            .HasForeignKey(x => x.RenewedFromId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Memberships_Previous");
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.PauseApprovedBy)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Memberships_PauseApprover");
    }
}
