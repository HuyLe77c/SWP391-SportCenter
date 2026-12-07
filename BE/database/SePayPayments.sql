-- Additive SQL-only upgrade for the current database. Use this OR EF migration, not both.
-- Does not mark EF migrations as applied. Backup/review before applying to business databases.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.Payments', N'Provider') IS NULL
BEGIN
EXEC(N'ALTER TABLE [dbo].[Payments] DROP CONSTRAINT [CK_Payments_Method];

ALTER TABLE [dbo].[Payments] DROP CONSTRAINT [CK_Payments_PaidAt];

DROP INDEX [IX_Payments_Revenue] ON [dbo].[Payments];
DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N''[dbo].[Payments]'') AND [c].[name] = N''Method'');
IF @var IS NOT NULL EXEC(N''ALTER TABLE [dbo].[Payments] DROP CONSTRAINT '' + @var + '';'');
ALTER TABLE [dbo].[Payments] ALTER COLUMN [Method] varchar(20) NOT NULL;
ALTER TABLE [dbo].[Payments] ADD DEFAULT ''Cash'' FOR [Method];
CREATE INDEX [IX_Payments_Revenue] ON [dbo].[Payments] ([Status], [PaidAt]) INCLUDE ([Amount], [Method]);

ALTER TABLE [dbo].[Payments] ADD [AccountHolder] nvarchar(150) NULL;

ALTER TABLE [dbo].[Payments] ADD [BankAccountNumber] nvarchar(50) NULL;

ALTER TABLE [dbo].[Payments] ADD [BankCode] nvarchar(50) NULL;

ALTER TABLE [dbo].[Payments] ADD [BankSubAccount] nvarchar(50) NULL;

ALTER TABLE [dbo].[Payments] ADD [ExpiresAt] datetime2(3) NULL;

ALTER TABLE [dbo].[Payments] ADD [FulfillmentSnapshotJson] nvarchar(max) NULL;

ALTER TABLE [dbo].[Payments] ADD [IsTest] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [dbo].[Payments] ADD [Provider] varchar(20) NULL;

ALTER TABLE [dbo].[Payments] ADD [ProviderTransactionId] bigint NULL;

ALTER TABLE [dbo].[Payments] ADD [TransferReference] varchar(60) NULL;

');
EXEC(N'CREATE TABLE [dbo].[SePayPaymentEvents] (
    [ProviderTransactionId] bigint NOT NULL,
    [IsTest] bit NOT NULL,
    [Gateway] nvarchar(50) NOT NULL,
    [AccountNumber] nvarchar(50) NOT NULL,
    [SubAccount] nvarchar(50) NULL,
    [TransactionAt] datetime2(3) NOT NULL,
    [ReceivedAt] datetime2(3) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Direction] nvarchar(10) NOT NULL,
    [TransferReference] nvarchar(60) NULL,
    [ReferenceCode] nvarchar(150) NULL,
    [PaymentId] uniqueidentifier NULL,
    [Disposition] nvarchar(40) NOT NULL,
    [Reason] nvarchar(300) NOT NULL,
    [PayloadDigest] char(64) NOT NULL,
    [PayloadConflictCount] int NOT NULL,
    [LastConflictAt] datetime2(3) NULL,
    [Version] rowversion NOT NULL,
    CONSTRAINT [PK_SePayPaymentEvents] PRIMARY KEY ([IsTest], [ProviderTransactionId]),
    CONSTRAINT [FK_SePayPaymentEvents_Payments_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [dbo].[Payments] ([PaymentId])
);

CREATE UNIQUE INDEX [IX_Payments_IsTest_ProviderTransactionId] ON [dbo].[Payments] ([IsTest], [ProviderTransactionId]) WHERE ProviderTransactionId IS NOT NULL;

CREATE INDEX [IX_Payments_Method_Status_ExpiresAt] ON [dbo].[Payments] ([Method], [Status], [ExpiresAt]);

CREATE UNIQUE INDEX [IX_Payments_TransferReference] ON [dbo].[Payments] ([TransferReference]) WHERE TransferReference IS NOT NULL;

ALTER TABLE [dbo].[Payments] ADD CONSTRAINT [CK_Payments_Method] CHECK (Method IN (''Cash'',''BankTransfer''));

ALTER TABLE [dbo].[Payments] ADD CONSTRAINT [CK_Payments_PaidAt] CHECK (Status <> ''Succeeded'' OR (PaidAt IS NOT NULL AND (Method <> ''Cash'' OR ReceivedBy IS NOT NULL)));

ALTER TABLE [dbo].[Payments] ADD CONSTRAINT [CK_Payments_Provider] CHECK ((Method = ''Cash'' AND Provider IS NULL AND TransferReference IS NULL AND ExpiresAt IS NULL AND BankCode IS NULL AND BankAccountNumber IS NULL AND BankSubAccount IS NULL AND AccountHolder IS NULL AND FulfillmentSnapshotJson IS NULL AND ProviderTransactionId IS NULL AND IsTest = 0) OR (Method = ''BankTransfer'' AND Provider IS NOT NULL AND Provider = ''SePay'' AND TransferReference IS NOT NULL AND ExpiresAt IS NOT NULL AND BankCode IS NOT NULL AND BankAccountNumber IS NOT NULL AND AccountHolder IS NOT NULL AND FulfillmentSnapshotJson IS NOT NULL AND ISJSON(FulfillmentSnapshotJson) = 1 AND ReceivedBy IS NULL AND Amount > 0 AND Amount = FLOOR(Amount) AND ExpiresAt > CreatedAt AND (Status <> ''Succeeded'' OR ProviderTransactionId IS NOT NULL)));

CREATE INDEX [IX_SePayPaymentEvents_Disposition_ReceivedAt] ON [dbo].[SePayPaymentEvents] ([Disposition], [ReceivedAt]);

CREATE INDEX [IX_SePayPaymentEvents_PaymentId] ON [dbo].[SePayPaymentEvents] ([PaymentId]);

UPDATE dbo.Settings SET ValueJson = JSON_MODIFY(ValueJson, ''$.methods'', JSON_QUERY(''["Cash","BankTransfer"]'')) WHERE Name = ''paymentPolicy'';


');
END
COMMIT;
GO
