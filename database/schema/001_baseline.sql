/* Run against ProjectFlowDb. This baseline is also represented by EF Core model configuration. */
IF OBJECT_ID('dbo.Customers','U') IS NULL
CREATE TABLE dbo.Customers(
 Id uniqueidentifier NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
 TenantId uniqueidentifier NOT NULL,
 Code nvarchar(40) NOT NULL,
 Name nvarchar(200) NOT NULL,
 Email nvarchar(320) NULL,
 Phone nvarchar(40) NULL,
 Status nvarchar(30) NOT NULL CONSTRAINT DF_Customers_Status DEFAULT('Active'),
 IsDeleted bit NOT NULL CONSTRAINT DF_Customers_IsDeleted DEFAULT(0),
 CreatedBy uniqueidentifier NOT NULL,
 CreatedAtUtc datetime2(7) NOT NULL CONSTRAINT DF_Customers_CreatedAt DEFAULT SYSUTCDATETIME(),
 UpdatedBy uniqueidentifier NULL,
 UpdatedAtUtc datetime2(7) NULL,
 RowVersion rowversion NOT NULL,
 CONSTRAINT UQ_Customers_Tenant_Code UNIQUE(TenantId,Code)
);
IF OBJECT_ID('dbo.AuditLogs','U') IS NULL
CREATE TABLE dbo.AuditLogs(
 Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
 TenantId uniqueidentifier NULL, BranchId uniqueidentifier NULL, UserId uniqueidentifier NULL,
 ActionType nvarchar(40) NOT NULL, EntityName nvarchar(100) NOT NULL, EntityId nvarchar(100) NULL,
 OldValuesJson nvarchar(max) NULL, NewValuesJson nvarchar(max) NULL,
 TimestampUtc datetime2(7) NOT NULL CONSTRAINT DF_AuditLogs_Time DEFAULT SYSUTCDATETIME(),
 IpAddress nvarchar(64) NULL, DeviceInformation nvarchar(512) NULL,
 Result nvarchar(30) NOT NULL CONSTRAINT DF_AuditLogs_Result DEFAULT('Success'),
 Source nvarchar(40) NOT NULL CONSTRAINT DF_AuditLogs_Source DEFAULT('Application')
);
CREATE INDEX IX_AuditLogs_Tenant_Time ON dbo.AuditLogs(TenantId,TimestampUtc DESC);
