using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class SePayPaymentEventConfiguration : IEntityTypeConfiguration<SePayPaymentEvent>
{
    public void Configure(EntityTypeBuilder<SePayPaymentEvent> builder)
    {
        builder.ToTable("SePayPaymentEvents", "dbo");
        builder.HasKey(x => new { x.IsTest, x.ProviderTransactionId });
        builder.Property(x => x.ProviderTransactionId).ValueGeneratedNever();
        builder.Property(x => x.Gateway).HasMaxLength(50);
        builder.Property(x => x.AccountNumber).HasMaxLength(50);
        builder.Property(x => x.SubAccount).HasMaxLength(50);
        builder.Property(x => x.TransactionAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.ReceivedAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.LastConflictAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.Amount).HasColumnType("decimal(18,2)");
        builder.Property(x => x.Direction).HasMaxLength(10);
        builder.Property(x => x.TransferReference).HasMaxLength(60);
        builder.Property(x => x.ReferenceCode).HasMaxLength(150);
        builder.Property(x => x.Disposition).HasMaxLength(40);
        builder.Property(x => x.Reason).HasMaxLength(300);
        builder.Property(x => x.PayloadDigest).HasColumnType("char(64)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => new { x.Disposition, x.ReceivedAt });
        builder.HasIndex(x => x.PaymentId);
    }
}
