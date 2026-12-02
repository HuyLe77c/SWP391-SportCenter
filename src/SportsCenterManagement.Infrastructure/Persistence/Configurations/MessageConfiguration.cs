using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("Messages", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Communication_Type", "MessageType IN ('Notification','SupportRequest','SupportReply')");
            table.HasCheckConstraint("CK_Communication_Status", "Status IS NULL OR Status IN ('Open','InProgress','Resolved','Closed')");
            table.HasCheckConstraint("CK_Communication_Request", "MessageType <> 'SupportRequest' OR (MemberId IS NOT NULL AND Code IS NOT NULL AND Subject IS NOT NULL AND Status IS NOT NULL)");
            table.HasCheckConstraint("CK_Communication_Reply", "MessageType <> 'SupportReply' OR (ParentMessageId IS NOT NULL AND SenderUserId IS NOT NULL)");
            table.HasCheckConstraint("CK_Communication_Notification", "MessageType <> 'Notification' OR RecipientUserId IS NOT NULL");
        });
        builder.HasKey(x => x.MessageId);
        builder.Property(x => x.MessageId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.MessageType).HasColumnType("varchar(14)").IsRequired();
        builder.Property(x => x.ParentMessageId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.MemberId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.SenderUserId).HasColumnType("nvarchar(450)");
        builder.Property(x => x.RecipientUserId).HasColumnType("nvarchar(450)");
        builder.Property(x => x.AssignedToUserId).HasColumnType("nvarchar(450)");
        builder.Property(x => x.Code).HasColumnType("nvarchar(30)");
        builder.Property(x => x.Category).HasColumnType("nvarchar(50)");
        builder.Property(x => x.Subject).HasColumnType("nvarchar(200)");
        builder.Property(x => x.Body).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.Status).HasColumnType("varchar(10)");
        builder.Property(x => x.RelatedType).HasColumnType("varchar(40)");
        builder.Property(x => x.RelatedId).HasColumnType("uniqueidentifier");
        builder.Property(x => x.IsRead).HasColumnType("bit").HasDefaultValue(false).ValueGeneratedNever();
        builder.Property(x => x.ReadAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.ResolvedAt).HasColumnType("datetime2(3)");
        builder.Property(x => x.Version).IsRowVersion();
        builder.HasIndex(x => x.Code, "UX_Communication_Code").IsUnique().HasFilter("Code IS NOT NULL");
        builder.HasIndex(x => new { x.RecipientUserId, x.Category, x.RelatedType, x.RelatedId }, "UX_Notification_Event")
            .IsUnique().HasFilter("MessageType = 'Notification' AND RelatedId IS NOT NULL");
        builder.HasIndex(x => new { x.RecipientUserId, x.IsRead, x.CreatedAt }, "IX_Communication_Recipient").IsDescending(false, false, true);
        builder.HasIndex(x => new { x.ParentMessageId, x.CreatedAt }, "IX_Communication_Thread");
        builder.HasIndex(x => new { x.MessageType, x.Status, x.CreatedAt }, "IX_Communication_Support").IsDescending(false, false, true);
        builder.HasOne<Message>().WithMany()
            .HasForeignKey(x => x.ParentMessageId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Communication_Parent");
        builder.HasOne<Member>().WithMany()
            .HasForeignKey(x => x.MemberId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Communication_Member");
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.SenderUserId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Communication_Sender");
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.RecipientUserId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Communication_Recipient");
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(x => x.AssignedToUserId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Communication_Assignee");
    }
}
