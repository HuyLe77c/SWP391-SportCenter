using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SportsCenterManagement.Infrastructure.Persistence.Migrations;

[DbContext(typeof(SportsCenterDbContext))]
[Migration("20261202190000_NotificationEventUniqueness")]
public sealed class NotificationEventUniqueness : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT RecipientUserId,Category,RelatedType,RelatedId FROM dbo.Messages
                WHERE MessageType='Notification' AND RelatedId IS NOT NULL
                GROUP BY RecipientUserId,Category,RelatedType,RelatedId HAVING COUNT(*)>1)
                THROW 51001, 'Duplicate notification events require audited reconciliation before migration.', 1;
            CREATE UNIQUE INDEX UX_Notification_Event ON dbo.Messages(RecipientUserId,Category,RelatedType,RelatedId)
                WHERE MessageType='Notification' AND RelatedId IS NOT NULL;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropIndex("UX_Notification_Event", "Messages", "dbo");
}
