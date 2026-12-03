using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Orders_Amounts", "Subtotal >= 0 AND DiscountAmount >= 0 AND TaxAmount >= 0 AND Subtotal >= DiscountAmount");
            table.HasCheckConstraint("CK_Orders_Type", "OrderType IN ('Membership','PTService')");
            table.HasCheckConstraint("CK_Orders_Plan", "OrderType <> 'Membership' OR PlanId IS NOT NULL");
            table.HasCheckConstraint("CK_Orders_Status", "Status IN ('Draft','PendingPayment','Paid','Cancelled')");
        });
        builder.HasKey(x => x.OrderId);
        builder.Property(x => x.OrderId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.OrderNumber).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.MemberId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.PlanId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.OrderType).HasColumnType("varchar(12)").IsRequired();
        builder.Property(x => x.Subtotal).HasColumnType("decimal(18,2)");
        builder.Property(x => x.DiscountAmount).HasColumnType("decimal(18,2)").HasDefaultValue(0);
        builder.Property(x => x.TaxAmount).HasColumnType("decimal(18,2)").HasDefaultValue(0);
        builder.Property(x => x.TotalAmount).HasColumnType("decimal(20,2)")
            .HasComputedColumnSql("Subtotal - DiscountAmount + TaxAmount", stored: true)
            .IsRequired(false);
        builder.Property(x => x.Status).HasColumnType("varchar(14)").IsRequired().HasDefaultValue("PendingPayment");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)");
        builder.Property(x => x.UpdatedAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.OrderNumber, "UX_Orders_Code").IsUnique();
        builder.HasIndex(x => new { x.MemberId, x.CreatedAt }, "IX_Orders_MemberDate").IsDescending(false, true);
        builder.HasOne<Member>().WithMany()
            .HasForeignKey(x => x.MemberId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Orders_Member");
        builder.HasOne<Plan>().WithMany()
            .HasForeignKey(x => x.PlanId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Orders_Plan");
    }
}
