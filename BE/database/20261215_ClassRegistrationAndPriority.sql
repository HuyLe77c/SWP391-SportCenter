-- Existing SQL-only installations. Matches AddClassRegistrationType and AddPlanPriority.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.Classes', N'RegistrationType') IS NULL
    ALTER TABLE dbo.Classes ADD RegistrationType varchar(16) NOT NULL
        CONSTRAINT DF_Classes_RegistrationType DEFAULT ('Both') WITH VALUES;
IF OBJECT_ID(N'dbo.CK_Classes_RegistrationType', N'C') IS NULL
    EXEC(N'ALTER TABLE dbo.Classes WITH CHECK ADD CONSTRAINT CK_Classes_RegistrationType
        CHECK (RegistrationType IN (''SingleSession'',''FullCourse'',''Both''))');
IF COL_LENGTH(N'dbo.Plans', N'Priority') IS NULL
    ALTER TABLE dbo.Plans ADD Priority int NOT NULL CONSTRAINT DF_Plans_Priority DEFAULT (1) WITH VALUES;
IF OBJECT_ID(N'dbo.CK_Plans_Priority', N'C') IS NULL
    EXEC(N'ALTER TABLE dbo.Plans WITH CHECK ADD CONSTRAINT CK_Plans_Priority CHECK (Priority >= 1)');
COMMIT;
GO
