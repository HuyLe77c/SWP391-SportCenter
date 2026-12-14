-- SportsCenterManagement: Somee SQL Server, one batch. Back up the selected database first.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRY
    IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL
        THROW 51000, 'Missing EF migrations history. Check the selected database.', 1;
    BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WITH (UPDLOCK, HOLDLOCK)
                   WHERE MigrationId = N'20261207045249_AddSePayPayments')
        THROW 51001, 'Expected AddSePayPayments. Review older migrations first.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory
                   WHERE MigrationId = N'20261208072500_AddClassSessionRoomId')
    BEGIN
        IF COL_LENGTH('dbo.ClassSessions','RoomId') IS NOT NULL
            THROW 51002, 'RoomId exists without migration history. Review schema first.', 1;
        EXEC(N'ALTER TABLE dbo.ClassSessions ADD RoomId uniqueidentifier NULL;');
        EXEC(N'CREATE INDEX IX_Sessions_Room ON dbo.ClassSessions(RoomId, StartAt, EndAt);');
        EXEC(N'ALTER TABLE dbo.ClassSessions ADD CONSTRAINT FK_Sessions_Room FOREIGN KEY (RoomId) REFERENCES dbo.Rooms(RoomId);');
        INSERT dbo.__EFMigrationsHistory(MigrationId, ProductVersion)
        VALUES (N'20261208072500_AddClassSessionRoomId', N'10.0.16');
    END;

    IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory
                   WHERE MigrationId = N'20261214013252_AddClassRegistrationType')
    BEGIN
        IF COL_LENGTH('dbo.Classes','RegistrationType') IS NOT NULL
            THROW 51003, 'RegistrationType exists without migration history. Review schema first.', 1;
        EXEC(N'ALTER TABLE dbo.Classes ADD RegistrationType varchar(16) NOT NULL DEFAULT ''Both'';');
        EXEC(N'ALTER TABLE dbo.Classes ADD CONSTRAINT CK_Classes_RegistrationType CHECK (RegistrationType IN (''SingleSession'',''FullCourse'',''Both''));');
        INSERT dbo.__EFMigrationsHistory(MigrationId, ProductVersion)
        VALUES (N'20261214013252_AddClassRegistrationType', N'10.0.16');
    END;
    IF COL_LENGTH('dbo.ClassSessions','RoomId') IS NULL OR COL_LENGTH('dbo.Classes','RegistrationType') IS NULL
        THROW 51004, 'Migration history does not match the schema.', 1;
    COMMIT TRANSACTION;
    SELECT DB_NAME() AS DatabaseName, 'OK' AS MigrationStatus;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
