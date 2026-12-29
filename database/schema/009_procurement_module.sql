/*
Incremental script — Procurement module.
  PurchaseRequisitions, RequisitionLines, RequestForQuotations, SupplierQuotations, GoodsReceiptNotes
  (same definitions as 001_full_schema.sql — safe to run again).
*/
IF OBJECT_ID('dbo.PurchaseRequisitions', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PurchaseRequisitions (
        Id              uniqueidentifier NOT NULL CONSTRAINT PK_PurchaseRequisitions PRIMARY KEY,
        TenantId        uniqueidentifier NOT NULL,
        ProjectId       uniqueidentifier NOT NULL,
        Number          nvarchar(40) NOT NULL,
        RequiredByDate  datetime2 NULL,
        Status          nvarchar(max) NOT NULL,
        Remarks         nvarchar(max) NULL,
        RequestedBy     uniqueidentifier NOT NULL,
        CreatedAtUtc    datetime2 NOT NULL,
        ApprovedBy      uniqueidentifier NULL,
        ApprovedAtUtc   datetime2 NULL,
        RejectionReason nvarchar(max) NULL
    );
    CREATE UNIQUE INDEX IX_PurchaseRequisitions_TenantId_Number ON dbo.PurchaseRequisitions (TenantId, Number);
END
GO

IF OBJECT_ID('dbo.RequisitionLines', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RequisitionLines (
        Id             uniqueidentifier NOT NULL CONSTRAINT PK_RequisitionLines PRIMARY KEY,
        TenantId       uniqueidentifier NOT NULL,
        RequisitionId  uniqueidentifier NOT NULL,
        LineNumber     int NOT NULL,
        ItemCode       nvarchar(max) NOT NULL,
        Description    nvarchar(max) NOT NULL,
        Quantity       decimal(18,3) NOT NULL,
        Unit           nvarchar(max) NOT NULL,
        EstimatedPrice decimal(18,2) NOT NULL
    );
    CREATE INDEX IX_RequisitionLines_RequisitionId_LineNumber ON dbo.RequisitionLines (RequisitionId, LineNumber);
END
GO

IF OBJECT_ID('dbo.RequestForQuotations', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RequestForQuotations (
        Id            uniqueidentifier NOT NULL CONSTRAINT PK_RequestForQuotations PRIMARY KEY,
        TenantId      uniqueidentifier NOT NULL,
        ProjectId     uniqueidentifier NOT NULL,
        RequisitionId uniqueidentifier NULL,
        Number        nvarchar(40) NOT NULL,
        Title         nvarchar(200) NOT NULL,
        DueDate       datetime2 NULL,
        Status        nvarchar(max) NOT NULL,
        CreatedBy     uniqueidentifier NOT NULL,
        CreatedAtUtc  datetime2 NOT NULL
    );
    CREATE UNIQUE INDEX IX_RequestForQuotations_TenantId_Number ON dbo.RequestForQuotations (TenantId, Number);
END
GO

IF OBJECT_ID('dbo.SupplierQuotations', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SupplierQuotations (
        Id             uniqueidentifier NOT NULL CONSTRAINT PK_SupplierQuotations PRIMARY KEY,
        TenantId       uniqueidentifier NOT NULL,
        RfqId          uniqueidentifier NOT NULL,
        VendorId       uniqueidentifier NOT NULL,
        Amount         decimal(18,2) NOT NULL,
        DeliveryDays   int NULL,
        ValidUntil     datetime2 NULL,
        Notes          nvarchar(max) NULL,
        Status         nvarchar(max) NOT NULL,
        ReceivedAtUtc  datetime2 NOT NULL
    );
    CREATE INDEX IX_SupplierQuotations_RfqId ON dbo.SupplierQuotations (RfqId);
END
GO

IF OBJECT_ID('dbo.GoodsReceiptNotes', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.GoodsReceiptNotes (
        Id             uniqueidentifier NOT NULL CONSTRAINT PK_GoodsReceiptNotes PRIMARY KEY,
        TenantId       uniqueidentifier NOT NULL,
        ProjectId      uniqueidentifier NOT NULL,
        PurchaseOrderId uniqueidentifier NULL,
        Number         nvarchar(40) NOT NULL,
        ReceivedDate   datetime2 NOT NULL,
        Remarks        nvarchar(max) NULL,
        ReceivedBy     uniqueidentifier NOT NULL,
        CreatedAtUtc   datetime2 NOT NULL
    );
    CREATE UNIQUE INDEX IX_GoodsReceiptNotes_TenantId_Number ON dbo.GoodsReceiptNotes (TenantId, Number);
END
GO

