-- Run against the existing SportsCenterManagement database to add training rooms.
USE [SportsCenterManagement];
GO
IF OBJECT_ID(N'dbo.Rooms', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Rooms (
        RoomId uniqueidentifier NOT NULL CONSTRAINT DF_Rooms_RoomId DEFAULT NEWSEQUENTIALID(),
        Code nvarchar(30) NOT NULL,
        Name nvarchar(150) NOT NULL,
        Capacity int NOT NULL,
        Description nvarchar(2000) NULL,
        IsActive bit NOT NULL CONSTRAINT DF_Rooms_IsActive DEFAULT 1,
        CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Rooms_CreatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_Rooms PRIMARY KEY (RoomId),
        CONSTRAINT CK_Rooms_Capacity CHECK (Capacity > 0)
    );

    CREATE UNIQUE INDEX UX_Rooms_Code ON dbo.Rooms (Code);
END
GO

IF OBJECT_ID(N'dbo.ClassSessions', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.ClassSessions', N'RoomId') IS NULL
BEGIN
    ALTER TABLE dbo.ClassSessions ADD RoomId uniqueidentifier NULL;
    ALTER TABLE dbo.ClassSessions ADD CONSTRAINT FK_Sessions_Room FOREIGN KEY (RoomId) REFERENCES dbo.Rooms (RoomId);
    CREATE INDEX IX_Sessions_Room ON dbo.ClassSessions (RoomId, StartAt, EndAt);
END
GO
