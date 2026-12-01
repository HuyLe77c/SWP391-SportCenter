using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class CreditChangeConfiguration : IEntityTypeConfiguration<CreditChange>
{
    public void Configure(EntityTypeBuilder<CreditChange> builder)
    {
        builder.ToTable("CreditHistory", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Credit_Type", "CreditType IN ('Class','PT')");
            table.HasCheckConstraint("CK_Credit_Reference", "SourceType IN ('Membership','Booking','PTSession','Attendance')");
            table.HasCheckConstraint("CK_Credit_Action", "ChangeType IN ('Grant','Reserve','Consume','Release','Adjust')");
            table.HasCheckConstraint("CK_Credit_Quantity", "Credits > 0");
            table.HasCheckConstraint("CK_Credit_AdjustReason", "ChangeType <> 'Adjust' OR Reason IS NOT NULL");
        });
        builder.HasKey(x => x.CreditChangeId);
        builder.Property(x => x.CreditChangeId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.MembershipId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.MemberId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.CreditType).HasColumnType("varchar(5)").IsRequired();
        builder.Property(x => x.SourceType).HasColumnType("varchar(10)").IsRequired();
        builder.Property(x => x.SourceId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.ChangeType).HasColumnType("varchar(7)").IsRequired();
        builder.Property(x => x.Credits).HasColumnType("int");
        builder.Property(x => x.Reason).HasColumnType("nvarchar(500)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)");
        builder.HasIndex(x => new { x.MembershipId, x.CreditType, x.SourceType, x.SourceId, x.ChangeType }, "UX_Credit_OneEffect").IsUnique().HasFilter("ChangeType IN ('Grant','Reserve','Consume','Release')");
        builder.HasIndex(x => new { x.MembershipId, x.CreditType, x.CreatedAt }, "IX_Credit_Balance");
        builder.HasOne<Membership>().WithMany()
            .HasForeignKey(x => x.MembershipId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Credit_Membership");
        builder.HasOne<Member>().WithMany()
            .HasForeignKey(x => x.MemberId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Credit_Member");
    }
}
