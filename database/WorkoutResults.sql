/* ---------------------------------------------------------------------------
   dbo.WorkoutResults
   ---------------------------------------------------------------------------
   The domain model and EF configuration always expected this table, but the
   deployed development database was created without it, so every workout-result
   call failed with "Invalid object name 'dbo.WorkoutResults'".

   Run this once against any database created from the manual schema:
       sqlcmd -S . -d SportsCenterManagement -E -i database/WorkoutResults.sql

   The script is idempotent: it does nothing when the table already exists.
--------------------------------------------------------------------------- */
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.WorkoutResults', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.WorkoutResults
    (
        WorkoutResultId       uniqueidentifier  NOT NULL
            CONSTRAINT PK_WorkoutResults PRIMARY KEY
            CONSTRAINT DF_WorkoutResults_Id DEFAULT NEWSEQUENTIALID(),
        MemberId              uniqueidentifier  NOT NULL,
        WorkoutPlanId         uniqueidentifier  NULL,
        WorkoutPlanItemId     uniqueidentifier  NULL,
        PTSessionId           uniqueidentifier  NULL,
        PerformedAt           datetime2(3)      NOT NULL,
        Status                varchar(20)       NULL,
        ActualSets            int               NULL,
        ActualRepetitions     int               NULL,
        ActualWeight          decimal(18,2)     NULL,
        ActualDurationSeconds int               NULL,
        Rating                int               NULL,
        Notes                 nvarchar(2000)    NULL,
        CreatedAt             datetime2(3)      NOT NULL
            CONSTRAINT DF_WorkoutResults_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy             nvarchar(450)     NULL,
        [Version]             rowversion        NOT NULL,

        CONSTRAINT FK_WorkoutResult_Member
            FOREIGN KEY (MemberId) REFERENCES dbo.Members (MemberId),
        CONSTRAINT FK_WorkoutResult_WorkoutPlan
            FOREIGN KEY (WorkoutPlanId) REFERENCES dbo.WorkoutPlans (WorkoutPlanId)
    );

    CREATE INDEX IX_WorkoutResults_MemberId ON dbo.WorkoutResults (MemberId);
    CREATE INDEX IX_WorkoutResults_WorkoutPlanId ON dbo.WorkoutResults (WorkoutPlanId);
END
GO
