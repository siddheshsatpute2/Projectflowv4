/*
Incremental script — System settings table (key → value per company).
  Numbering prefixes: Numbering.PurchaseOrder, .WorkOrder, .Requisition, .Rfq, .Grn, .Inspection, .Ncr, .Invoice
  General: General.DefaultCurrency, General.FiscalYearStartMonth, General.PaymentTermsDays
*/
IF OBJECT_ID('dbo.SystemSettings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SystemSettings (
        Id           uniqueidentifier NOT NULL CONSTRAINT PK_SystemSettings PRIMARY KEY,
        TenantId     uniqueidentifier NOT NULL,
        [Key]        nvarchar(100) NOT NULL,
        Value        nvarchar(max) NOT NULL,
        UpdatedBy    uniqueidentifier NULL,
        UpdatedAtUtc datetime2 NOT NULL
    );
    CREATE UNIQUE INDEX IX_SystemSettings_TenantId_Key ON dbo.SystemSettings (TenantId, [Key]);
END
GO

