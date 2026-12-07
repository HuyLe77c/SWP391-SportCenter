using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Payments_Provider", "(Method = 'Cash' AND Provider IS NULL AND TransferReference IS NULL AND ExpiresAt IS NULL AND BankCode IS NULL AND BankAccountNumber IS NULL AND BankSubAccount IS NULL AND AccountHolder IS NULL AND FulfillmentSnapshotJson IS NULL AND ProviderTransactionId IS NULL AND IsTest = 0) OR (Method = 'BankTransfer' AND Provider IS NOT NULL AND Provider = 'SePay' AND TransferReference IS NOT NULL AND ExpiresAt IS NOT NULL AND BankCode IS NOT NULL AND BankAccountNumber IS NOT NULL AND AccountHolder IS NOT NULL AND FulfillmentSnapshotJson IS NOT NULL AND ISJSON(FulfillmentSnapshotJson) = 1 AND ReceivedBy IS NULL AND Amount > 0 AND Amount = FLOOR(Amount) AND ExpiresAt > CreatedAt AND (Status <> 'Succeeded' OR ProviderTransactionId IS NOT NULL))");
            table.HasCheckConstraint("CK_Payments_Amount", "Amount >= 0");
            table.HasCheckConstraint("CK_Payments_Currency", "Currency = 'VND'");
            table.HasCheckConstraint("CK_Payments_Method", "Method IN ('Cash','BankTransfer')");
            table.HasCheckConstraint("CK_Payments_Status", "Status IN ('Pending','Succeeded','Failed','Expired','Cancelled')");
            table.HasCheckConstraint("CK_Payments_PaidAt", "Status <> 'Succeeded' OR (PaidAt IS NOT NULL AND (Method <> 'Cash' OR ReceivedBy IS NOT NULL))");
        });
        builder.HasKey(x => x.PaymentId);
        builder.Property(x => x.PaymentId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.PaymentNumber).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.OrderId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.MemberId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.Amount).HasColumnType("decimal(18,2)");
        builder.Property(x => x.Currency).HasColumnType("char(3)").IsRequired().HasDefaultValue("VND");
        builder.Property(x => x.Method).HasColumnType("varchar(20)").IsRequired().HasDefaultValue("Cash");
        builder.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired().HasDefaultValue("Pending");
        builder.Property(x => x.PaidAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.ReceivedBy).HasColumnType("uniqueidentifier");
        builder.Property(x => x.ReceiptCode).HasColumnType("nvarchar(30)");
        builder.Property(x => x.ReceiptTime).HasColumnType("datetime2(3)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.Version).IsRowVersion();
        builder.Property(x => x.Provider).HasColumnType("varchar(20)");
        builder.Property(x => x.TransferReference).HasColumnType("varchar(60)");
        builder.Property(x => x.ExpiresAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.BankCode).HasMaxLength(50);
        builder.Property(x => x.BankAccountNumber).HasMaxLength(50);
        builder.Property(x => x.BankSubAccount).HasMaxLength(50);
        builder.Property(x => x.AccountHolder).HasMaxLength(150);
        builder.HasIndex(x => x.TransferReference).IsUnique().HasFilter("TransferReference IS NOT NULL");
        builder.HasIndex(x => new { x.IsTest, x.ProviderTransactionId }).IsUnique().HasFilter("ProviderTransactionId IS NOT NULL");
        builder.HasIndex(x => new { x.Method, x.Status, x.ExpiresAt });
        builder.HasIndex(x => x.PaymentNumber, "UX_Payments_Code").IsUnique();
        builder.HasIndex(x => x.ReceiptCode, "UX_Payments_Receipt").IsUnique().HasFilter("ReceiptCode IS NOT NULL");
        builder.HasIndex(x => x.OrderId, "UX_Payments_OneSuccessPerOrder").IsUnique().HasFilter("Status = 'Succeeded'");
        builder.HasIndex(x => new { x.Status, x.PaidAt }, "IX_Payments_Revenue").IncludeProperties(x => new { x.Amount, x.Method });
        builder.HasOne<Order>().WithMany()
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Payments_Order");
        builder.HasOne<Member>().WithMany()
            .HasForeignKey(x => x.MemberId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Payments_Member");
        builder.HasOne<Employee>().WithMany()
            .HasForeignKey(x => x.ReceivedBy)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Payments_Receiver");
    }
}
