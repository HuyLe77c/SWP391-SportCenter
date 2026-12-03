-- Additive migration: never deletes existing notification history.
-- Resolve any pre-existing duplicates explicitly before applying this index.
SET XACT_ABORT ON;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.Messages') AND name='UX_Notification_Event')
BEGIN
    IF EXISTS (
        SELECT RecipientUserId, Category, RelatedType, RelatedId FROM dbo.Messages
        WHERE MessageType='Notification' AND RelatedId IS NOT NULL
        GROUP BY RecipientUserId, Category, RelatedType, RelatedId HAVING COUNT(*)>1
    ) THROW 51001, 'Duplicate notification events require audited reconciliation before migration.', 1;
    CREATE UNIQUE INDEX UX_Notification_Event
        ON dbo.Messages(RecipientUserId, Category, RelatedType, RelatedId)
        WHERE MessageType='Notification' AND RelatedId IS NOT NULL;
END;
