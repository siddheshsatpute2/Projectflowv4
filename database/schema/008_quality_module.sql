/*
Incremental script — Quality module.
  - QualityInspections: stage, work order, inspector, parameter, spec, actual measurement
  - NonConformances: NCR with severity, corrective / preventive action, closure
*/

IF COL_LENGTH('dbo.QualityInspections', 'InspectionStage') IS NULL
    ALTER TABLE dbo.QualityInspections ADD InspectionStage nvarchar(max) NOT NULL CONSTRAINT DF_QualityInspections_Stage DEFAULT 'InProcess';
IF COL_LENGTH('dbo.QualityInspections', 'WorkOrderId') IS NULL
    ALTER TABLE dbo.QualityInspections ADD WorkOrderId uniqueidentifier NULL;
IF COL_LENGTH('dbo.QualityInspections', 'InspectorId') IS NULL
    ALTER TABLE dbo.QualityInspections ADD InspectorId uniqueidentifier NULL;
IF COL_LENGTH('dbo.QualityInspections', 'Parameters') IS NULL
    ALTER TABLE dbo.QualityInspections ADD Parameters nvarchar(max) NULL;
IF COL_LENGTH('dbo.QualityInspections', 'RequiredSpec') IS NULL
    ALTER TABLE dbo.QualityInspections ADD RequiredSpec nvarchar(max) NULL;
IF COL_LENGTH('dbo.QualityInspections', 'ActualMeasurement') IS NULL
    ALTER TABLE dbo.QualityInspections ADD ActualMeasurement nvarchar(max) NULL;
GO

IF OBJECT_ID('dbo.NonConformances', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.NonConformances (
        Id                 uniqueidentifier NOT NULL CONSTRAINT PK_NonConformances PRIMARY KEY,
        TenantId           uniqueidentifier NOT NULL,
        ProjectId          uniqueidentifier NOT NULL,
        InspectionId       uniqueidentifier NULL,
        NcrNumber          nvarchar(60) NOT NULL,
        Description        nvarchar(1000) NOT NULL,
        Severity           nvarchar(max) NOT NULL,
        Status             nvarchar(max) NOT NULL,
        CorrectiveAction   nvarchar(max) NULL,
        PreventiveAction   nvarchar(max) NULL,
        AssignedToUserId   uniqueidentifier NULL,
        RaisedBy           uniqueidentifier NOT NULL,
        RaisedAtUtc        datetime2 NOT NULL,
        ClosedBy           uniqueidentifier NULL,
        ClosedAtUtc        datetime2 NULL
    );
    CREATE UNIQUE INDEX IX_NonConformances_TenantId_NcrNumber ON dbo.NonConformances (TenantId, NcrNumber);
END
GO
