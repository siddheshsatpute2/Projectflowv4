/*
Incremental script — run this if you already created the database from 001_full_schema.sql earlier.

Adds:
  - LoginHistory.SessionId and LoginHistory.LogoutAtUtc  (session tracking: login time, logout time, session id)
  - ProjectPlans table (the planning record: assigned to, target date, weightage, hours, critical %, lock)
*/

IF COL_LENGTH('dbo.LoginHistory', 'SessionId') IS NULL
    ALTER TABLE dbo.LoginHistory ADD SessionId uniqueidentifier NULL;

IF COL_LENGTH('dbo.LoginHistory', 'LogoutAtUtc') IS NULL
    ALTER TABLE dbo.LoginHistory ADD LogoutAtUtc datetime2 NULL;
GO

IF OBJECT_ID('dbo.ProjectPlans', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProjectPlans (
        Id                    uniqueidentifier NOT NULL CONSTRAINT PK_ProjectPlans PRIMARY KEY,
        TenantId              uniqueidentifier NOT NULL,
        ProjectId             uniqueidentifier NOT NULL,
        AssignedToUserId      uniqueidentifier NULL,
        PlannedStartDate      datetime2 NULL,
        TargetCompletionDate  datetime2 NOT NULL,
        WeightagePercent      decimal(5,2) NOT NULL,
        EstimatedHours        decimal(9,2) NOT NULL,
        CriticalPercent       decimal(5,2) NOT NULL,
        Status                nvarchar(max) NOT NULL,
        Notes                 nvarchar(max) NULL,
        LockedByUserId        uniqueidentifier NULL,
        LockedAtUtc           datetime2 NULL,
        CreatedBy             uniqueidentifier NOT NULL,
        CreatedAtUtc          datetime2 NOT NULL,
        UpdatedBy             uniqueidentifier NULL,
        UpdatedAtUtc          datetime2 NULL,
        RowVersion            rowversion NOT NULL
    );
    CREATE UNIQUE INDEX IX_ProjectPlans_ProjectId ON dbo.ProjectPlans (ProjectId);
END
GO
