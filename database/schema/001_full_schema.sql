/*
ProjectFlow — full database schema (SQL Server).

Run in SSMS on your laptop, against the ProjectFlowDb database:
    1. database/schema/000_create_database.sql   (creates the database + login)
    2. database/schema/001_full_schema.sql       (this file — all tables)
    3. start the API once — it seeds permissions, roles and the Super Admin

The script is re-runnable: every statement is guarded with IF OBJECT_ID(...) IS NULL.
Tables match the EF Core model exactly (same names, column names, types and indexes).
*/

SET NOCOUNT ON;
GO

/* =====================================================================
   Identity — ASP.NET Core Identity (Guid keys) + ProjectFlow columns
   ===================================================================== */

IF OBJECT_ID('dbo.AspNetUsers', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetUsers (
        Id                   uniqueidentifier NOT NULL CONSTRAINT PK_AspNetUsers PRIMARY KEY,
        UserName             nvarchar(256) NULL,
        NormalizedUserName   nvarchar(256) NULL,
        Email                nvarchar(256) NULL,
        NormalizedEmail      nvarchar(256) NULL,
        EmailConfirmed       bit NOT NULL,
        PasswordHash         nvarchar(max) NULL,
        SecurityStamp        nvarchar(max) NULL,
        ConcurrencyStamp     nvarchar(max) NULL,
        PhoneNumber          nvarchar(max) NULL,
        PhoneNumberConfirmed bit NOT NULL,
        TwoFactorEnabled     bit NOT NULL,
        LockoutEnd           datetimeoffset NULL,
        LockoutEnabled       bit NOT NULL,
        AccessFailedCount    int NOT NULL,
        -- ProjectFlow columns
        FullName             nvarchar(200) NOT NULL,
        TenantId             uniqueidentifier NULL,
        BranchId             uniqueidentifier NULL,
        DepartmentId         uniqueidentifier NULL,
        IsActive             bit NOT NULL,
        CreatedAtUtc         datetime2 NOT NULL,
        LastLoginAtUtc       datetime2 NULL,
        IsDeleted            bit NOT NULL,
        MfaSecret            nvarchar(max) NULL,
        MfaEnabled           bit NOT NULL,
        MfaEnabledAtUtc      datetime2 NULL
    );

    CREATE INDEX EmailIndex ON dbo.AspNetUsers (NormalizedEmail);
    CREATE UNIQUE INDEX UserNameIndex ON dbo.AspNetUsers (NormalizedUserName) WHERE [NormalizedUserName] IS NOT NULL;
    CREATE INDEX IX_AspNetUsers_TenantId_BranchId ON dbo.AspNetUsers (TenantId, BranchId);
END
GO

IF OBJECT_ID('dbo.AspNetRoles', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetRoles (
        Id               uniqueidentifier NOT NULL CONSTRAINT PK_AspNetRoles PRIMARY KEY,
        Name             nvarchar(256) NULL,
        NormalizedName   nvarchar(256) NULL,
        ConcurrencyStamp nvarchar(max) NULL,
        TenantId         uniqueidentifier NULL,
        Description      nvarchar(max) NULL,
        IsSystem         bit NOT NULL
    );

    CREATE UNIQUE INDEX RoleNameIndex ON dbo.AspNetRoles (NormalizedName) WHERE [NormalizedName] IS NOT NULL;
END
GO

IF OBJECT_ID('dbo.AspNetUserRoles', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetUserRoles (
        UserId uniqueidentifier NOT NULL,
        RoleId uniqueidentifier NOT NULL,
        CONSTRAINT PK_AspNetUserRoles PRIMARY KEY (UserId, RoleId)
    );
    CREATE INDEX IX_AspNetUserRoles_RoleId ON dbo.AspNetUserRoles (RoleId);
END
GO

IF OBJECT_ID('dbo.AspNetUserClaims', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetUserClaims (
        Id         int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AspNetUserClaims PRIMARY KEY,
        UserId     uniqueidentifier NOT NULL,
        ClaimType  nvarchar(max) NULL,
        ClaimValue nvarchar(max) NULL
    );
    CREATE INDEX IX_AspNetUserClaims_UserId ON dbo.AspNetUserClaims (UserId);
END
GO

IF OBJECT_ID('dbo.AspNetRoleClaims', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetRoleClaims (
        Id         int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AspNetRoleClaims PRIMARY KEY,
        RoleId     uniqueidentifier NOT NULL,
        ClaimType  nvarchar(max) NULL,
        ClaimValue nvarchar(max) NULL
    );
    CREATE INDEX IX_AspNetRoleClaims_RoleId ON dbo.AspNetRoleClaims (RoleId);
END
GO

IF OBJECT_ID('dbo.AspNetUserLogins', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetUserLogins (
        LoginProvider       nvarchar(450) NOT NULL,
        ProviderKey         nvarchar(450) NOT NULL,
        ProviderDisplayName nvarchar(max) NULL,
        UserId              uniqueidentifier NOT NULL,
        CONSTRAINT PK_AspNetUserLogins PRIMARY KEY (LoginProvider, ProviderKey)
    );
    CREATE INDEX IX_AspNetUserLogins_UserId ON dbo.AspNetUserLogins (UserId);
END
GO

IF OBJECT_ID('dbo.AspNetUserTokens', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetUserTokens (
        UserId        uniqueidentifier NOT NULL,
        LoginProvider nvarchar(450) NOT NULL,
        Name          nvarchar(450) NOT NULL,
        Value         nvarchar(max) NULL,
        CONSTRAINT PK_AspNetUserTokens PRIMARY KEY (UserId, LoginProvider, Name)
    );
END
GO

IF OBJECT_ID('dbo.AspNetUserPasskeys', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AspNetUserPasskeys (
        UserId       uniqueidentifier NOT NULL,
        CredentialId varbinary(256) NOT NULL,
        Data         nvarchar(max) NULL,
        CONSTRAINT PK_AspNetUserPasskeys PRIMARY KEY (CredentialId)
    );
    CREATE INDEX IX_AspNetUserPasskeys_UserId ON dbo.AspNetUserPasskeys (UserId);
END
GO

/* =====================================================================
   Platform level (no tenant)
   ===================================================================== */

IF OBJECT_ID('dbo.Companies', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Companies (
        Id                uniqueidentifier NOT NULL CONSTRAINT PK_Companies PRIMARY KEY,
        Name              nvarchar(200) NOT NULL,
        Code              nvarchar(40) NOT NULL,
        ContactEmail      nvarchar(max) NULL,
        ContactPhone      nvarchar(max) NULL,
        Country           nvarchar(max) NULL,
        Gstin             nvarchar(max) NULL,
        SubscriptionPlan  nvarchar(max) NOT NULL,
        SeatLimit         int NULL,
        SubscriptionExpiresAtUtc datetime2 NULL,
        EnabledModules    nvarchar(max) NULL,
        IsActive          bit NOT NULL,
        IsSuspended       bit NOT NULL,
        CreatedAtUtc      datetime2 NOT NULL,
        SuspendedAtUtc    datetime2 NULL,
        SuspensionReason  nvarchar(max) NULL
    );
    CREATE UNIQUE INDEX IX_Companies_Code ON dbo.Companies (Code);
END
GO

IF OBJECT_ID('dbo.Permissions', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Permissions (
        Id          int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Permissions PRIMARY KEY,
        Module      nvarchar(60) NOT NULL,
        Action      nvarchar(40) NOT NULL,
        Description nvarchar(max) NULL
    );
    CREATE UNIQUE INDEX IX_Permissions_Module_Action ON dbo.Permissions (Module, Action);
END
GO

IF OBJECT_ID('dbo.RolePermissions', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RolePermissions (
        RoleId       uniqueidentifier NOT NULL,
        PermissionId int NOT NULL,
        CONSTRAINT PK_RolePermissions PRIMARY KEY (RoleId, PermissionId)
    );
END
GO

IF OBJECT_ID('dbo.LoginHistory', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.LoginHistory (
        Id            bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_LoginHistory PRIMARY KEY,
        UserId        uniqueidentifier NULL,
        TenantId      uniqueidentifier NULL,
        Username      nvarchar(256) NOT NULL,
        Success       bit NOT NULL,
        FailureReason nvarchar(max) NULL,
        IpAddress     nvarchar(max) NULL,
        UserAgent     nvarchar(max) NULL,
        TimestampUtc  datetime2 NOT NULL,
        SessionId     uniqueidentifier NULL,
        LogoutAtUtc   datetime2 NULL
    );
    CREATE INDEX IX_LoginHistory_UserId_TimestampUtc ON dbo.LoginHistory (UserId, TimestampUtc);
END
GO

IF OBJECT_ID('dbo.AuditLogs', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs (
        Id                bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
        TenantId          uniqueidentifier NULL,
        BranchId          uniqueidentifier NULL,
        UserId            uniqueidentifier NULL,
        Username          nvarchar(max) NULL,
        ActionType        nvarchar(40) NOT NULL,
        EntityName        nvarchar(100) NOT NULL,
        EntityId          nvarchar(max) NULL,
        OldValuesJson     nvarchar(max) NULL,
        NewValuesJson     nvarchar(max) NULL,
        TimestampUtc      datetime2 NOT NULL,
        IpAddress         nvarchar(max) NULL,
        DeviceInformation nvarchar(max) NULL,
        Result            nvarchar(max) NULL,
        Source            nvarchar(40) NOT NULL,
        CorrelationId     nvarchar(64) NULL
    );
    CREATE INDEX IX_AuditLogs_TenantId_TimestampUtc ON dbo.AuditLogs (TenantId, TimestampUtc);
END
GO

/* =====================================================================
   Tenant-owned tables (TenantId on every row)
   ===================================================================== */

IF OBJECT_ID('dbo.Branches', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Branches (
        Id           uniqueidentifier NOT NULL CONSTRAINT PK_Branches PRIMARY KEY,
        TenantId     uniqueidentifier NOT NULL,
        Name         nvarchar(200) NOT NULL,
        Code         nvarchar(40) NOT NULL,
        Address      nvarchar(max) NULL,
        City         nvarchar(max) NULL,
        State        nvarchar(max) NULL,
        IsActive     bit NOT NULL,
        IsDeleted    bit NOT NULL,
        CreatedAtUtc datetime2 NOT NULL,
        CreatedBy    uniqueidentifier NULL
    );
    CREATE UNIQUE INDEX IX_Branches_TenantId_Code ON dbo.Branches (TenantId, Code);
END
GO

IF OBJECT_ID('dbo.Departments', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Departments (
        Id           uniqueidentifier NOT NULL CONSTRAINT PK_Departments PRIMARY KEY,
        TenantId     uniqueidentifier NOT NULL,
        BranchId     uniqueidentifier NULL,
        Name         nvarchar(200) NOT NULL,
        Code         nvarchar(40) NOT NULL,
        IsActive     bit NOT NULL,
        IsDeleted    bit NOT NULL,
        CreatedAtUtc datetime2 NOT NULL
    );
    CREATE UNIQUE INDEX IX_Departments_TenantId_Code ON dbo.Departments (TenantId, Code);
END
GO

IF OBJECT_ID('dbo.UserPermissions', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserPermissions (
        Id           uniqueidentifier NOT NULL CONSTRAINT PK_UserPermissions PRIMARY KEY,
        TenantId     uniqueidentifier NOT NULL,
        UserId       uniqueidentifier NOT NULL,
        PermissionId int NOT NULL,
        IsGranted    bit NOT NULL
    );
    CREATE UNIQUE INDEX IX_UserPermissions_UserId_PermissionId ON dbo.UserPermissions (UserId, PermissionId);
END
GO

IF OBJECT_ID('dbo.RefreshTokens', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.RefreshTokens (
        Id                  uniqueidentifier NOT NULL CONSTRAINT PK_RefreshTokens PRIMARY KEY,
        UserId              uniqueidentifier NOT NULL,
        TenantId            uniqueidentifier NULL,
        TokenHash           nvarchar(128) NOT NULL,
        CreatedAtUtc        datetime2 NOT NULL,
        ExpiresAtUtc        datetime2 NOT NULL,
        RevokedAtUtc        datetime2 NULL,
        RevokedReason       nvarchar(max) NULL,
        ReplacedByTokenHash nvarchar(max) NULL,
        IpAddress           nvarchar(max) NULL,
        UserAgent           nvarchar(max) NULL
    );
    CREATE UNIQUE INDEX IX_RefreshTokens_TokenHash ON dbo.RefreshTokens (TokenHash);
END
GO

IF OBJECT_ID('dbo.Customers', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Customers (
        Id            uniqueidentifier NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
        TenantId      uniqueidentifier NOT NULL,
        Code          nvarchar(40) NOT NULL,
        Name          nvarchar(200) NOT NULL,
        ContactPerson nvarchar(max) NULL,
        Email         nvarchar(320) NULL,
        Phone         nvarchar(40) NULL,
        AddressLine   nvarchar(max) NULL,
        City          nvarchar(max) NULL,
        State         nvarchar(max) NULL,
        PostalCode    nvarchar(max) NULL,
        Country       nvarchar(80) NULL,
        Gstin         nvarchar(20) NULL,
        Notes         nvarchar(max) NULL,
        Status        nvarchar(max) NOT NULL,
        IsDeleted     bit NOT NULL,
        CreatedBy     uniqueidentifier NOT NULL,
        CreatedAtUtc  datetime2 NOT NULL,
        UpdatedBy     uniqueidentifier NULL,
        UpdatedAtUtc  datetime2 NULL,
        RowVersion    rowversion NOT NULL
    );
    CREATE UNIQUE INDEX IX_Customers_TenantId_Code ON dbo.Customers (TenantId, Code);
END
GO

IF OBJECT_ID('dbo.PurchaseOrders', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PurchaseOrders (
        Id                     uniqueidentifier NOT NULL CONSTRAINT PK_PurchaseOrders PRIMARY KEY,
        TenantId               uniqueidentifier NOT NULL,
        BranchId               uniqueidentifier NULL,
        CustomerId             uniqueidentifier NOT NULL,
        PoNumber               nvarchar(60) NOT NULL,
        ProjectName            nvarchar(200) NOT NULL,
        BuyerName              nvarchar(max) NULL,
        CustomerRepresentative nvarchar(max) NULL,
        Currency               nvarchar(10) NOT NULL,
        Quantity               decimal(18,3) NOT NULL,
        PoDate                 datetime2 NOT NULL,
        DeliveryDate           datetime2 NULL,
        Value                  decimal(18,2) NOT NULL,
        Terms                  nvarchar(max) NULL,
        Remarks                nvarchar(max) NULL,
        ConfirmationStatus     nvarchar(max) NOT NULL,
        CurrentRevision        int NOT NULL,
        ApprovalStatus         nvarchar(max) NOT NULL,
        IsDeleted              bit NOT NULL,
        CreatedBy              uniqueidentifier NOT NULL,
        CreatedAtUtc           datetime2 NOT NULL,
        UpdatedBy              uniqueidentifier NULL,
        UpdatedAtUtc           datetime2 NULL,
        RowVersion             rowversion NOT NULL
    );
    CREATE UNIQUE INDEX IX_PurchaseOrders_TenantId_PoNumber ON dbo.PurchaseOrders (TenantId, PoNumber);
END
GO

IF OBJECT_ID('dbo.PurchaseOrderRevisions', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PurchaseOrderRevisions (
        Id                 uniqueidentifier NOT NULL CONSTRAINT PK_PurchaseOrderRevisions PRIMARY KEY,
        TenantId           uniqueidentifier NOT NULL,
        PurchaseOrderId    uniqueidentifier NOT NULL,
        RevisionNumber     int NOT NULL,
        SnapshotJson       nvarchar(max) NOT NULL,
        ChangeSummary      nvarchar(max) NULL,
        AttachmentFileName nvarchar(max) NULL,
        AttachmentPath     nvarchar(max) NULL,
        CreatedBy          uniqueidentifier NOT NULL,
        CreatedAtUtc       datetime2 NOT NULL
    );
    CREATE UNIQUE INDEX IX_PurchaseOrderRevisions_PurchaseOrderId_RevisionNumber
        ON dbo.PurchaseOrderRevisions (PurchaseOrderId, RevisionNumber);
END
GO

IF OBJECT_ID('dbo.WorkOrders', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.WorkOrders (
        Id                    uniqueidentifier NOT NULL CONSTRAINT PK_WorkOrders PRIMARY KEY,
        TenantId              uniqueidentifier NOT NULL,
        ProjectId             uniqueidentifier NOT NULL,
        Number                nvarchar(40) NOT NULL,
        Product               nvarchar(200) NOT NULL,
        Quantity              decimal(18,3) NOT NULL,
        DepartmentId          uniqueidentifier NULL,
        SupervisorId          uniqueidentifier NULL,
        PlannedStartDate      datetime2 NULL,
        PlannedCompletionDate datetime2 NULL,
        ActualStartDate       datetime2 NULL,
        ActualCompletionDate  datetime2 NULL,
        Status                nvarchar(max) NOT NULL,
        Remarks               nvarchar(max) NULL,
        CreatedBy             uniqueidentifier NOT NULL,
        CreatedAtUtc          datetime2 NOT NULL,
        UpdatedBy             uniqueidentifier NULL,
        UpdatedAtUtc          datetime2 NULL,
        RowVersion            rowversion NOT NULL
    );
    CREATE UNIQUE INDEX IX_WorkOrders_TenantId_Number ON dbo.WorkOrders (TenantId, Number);
END
GO

IF OBJECT_ID('dbo.WorkOrderOperations', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.WorkOrderOperations (
        Id                uniqueidentifier NOT NULL CONSTRAINT PK_WorkOrderOperations PRIMARY KEY,
        TenantId          uniqueidentifier NOT NULL,
        WorkOrderId       uniqueidentifier NOT NULL,
        Sequence          int NOT NULL,
        Name              nvarchar(120) NOT NULL,
        MachineCode       nvarchar(max) NULL,
        OperatorId        uniqueidentifier NULL,
        PlannedQuantity   decimal(18,3) NOT NULL,
        CompletedQuantity decimal(18,3) NOT NULL,
        RejectedQuantity  decimal(18,3) NOT NULL,
        StartTime         datetime2 NULL,
        EndTime           datetime2 NULL,
        DowntimeMinutes   int NOT NULL,
        Status            nvarchar(max) NOT NULL,
        Remarks           nvarchar(max) NULL
    );
    CREATE INDEX IX_WorkOrderOperations_WorkOrderId_Sequence ON dbo.WorkOrderOperations (WorkOrderId, Sequence);
END
GO

IF OBJECT_ID('dbo.DesignDrawings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.DesignDrawings (
        Id                 uniqueidentifier NOT NULL CONSTRAINT PK_DesignDrawings PRIMARY KEY,
        TenantId           uniqueidentifier NOT NULL,
        ProjectId          uniqueidentifier NOT NULL,
        DesignNumber       nvarchar(max) NOT NULL,
        DrawingNumber      nvarchar(80) NOT NULL,
        Title              nvarchar(200) NOT NULL,
        Revision           int NOT NULL,
        AssignedEngineerId uniqueidentifier NULL,
        DesignStartDate    datetime2 NULL,
        SubmissionDate     datetime2 NULL,
        ReleaseDate        datetime2 NULL,
        Status             nvarchar(max) NOT NULL,
        Remarks            nvarchar(max) NULL,
        SubmittedBy        uniqueidentifier NULL,
        SubmittedAtUtc     datetime2 NULL,
        ReviewedBy         uniqueidentifier NULL,
        ReviewedAtUtc      datetime2 NULL,
        ApprovedBy         uniqueidentifier NULL,
        ApprovedAtUtc      datetime2 NULL,
        RejectionReason    nvarchar(max) NULL,
        ApprovalComments   nvarchar(max) NULL,
        CreatedBy          uniqueidentifier NOT NULL,
        CreatedAtUtc       datetime2 NOT NULL,
        UpdatedBy          uniqueidentifier NULL,
        UpdatedAtUtc       datetime2 NULL,
        RowVersion         rowversion NOT NULL
    );
    CREATE UNIQUE INDEX IX_DesignDrawings_ProjectId_DrawingNumber_Revision
        ON dbo.DesignDrawings (ProjectId, DrawingNumber, Revision);
END
GO

IF OBJECT_ID('dbo.Vendors', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Vendors (
        Id            uniqueidentifier NOT NULL CONSTRAINT PK_Vendors PRIMARY KEY,
        TenantId      uniqueidentifier NOT NULL,
        Code          nvarchar(40) NOT NULL,
        Name          nvarchar(200) NOT NULL,
        Gstin         nvarchar(max) NULL,
        Pan           nvarchar(max) NULL,
        ContactPerson nvarchar(max) NULL,
        Email         nvarchar(max) NULL,
        Phone         nvarchar(max) NULL,
        AddressLine   nvarchar(max) NULL,
        City          nvarchar(max) NULL,
        State         nvarchar(max) NULL,
        Country       nvarchar(max) NULL,
        PostalCode    nvarchar(max) NULL,
        BankDetails   nvarchar(max) NULL,
        PaymentTerms  nvarchar(max) NULL,
        Currency      nvarchar(max) NOT NULL,
        Category      nvarchar(max) NOT NULL,
        Rating        decimal(3,2) NOT NULL,
        Status        nvarchar(max) NOT NULL,
        IsDeleted     bit NOT NULL,
        CreatedBy     uniqueidentifier NOT NULL,
        CreatedAtUtc  datetime2 NOT NULL,
        UpdatedBy     uniqueidentifier NULL,
        UpdatedAtUtc  datetime2 NULL,
        RowVersion    rowversion NOT NULL
    );
    CREATE UNIQUE INDEX IX_Vendors_TenantId_Code ON dbo.Vendors (TenantId, Code);
END
GO

IF OBJECT_ID('dbo.PurchaseOrderLines', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PurchaseOrderLines (
        Id              uniqueidentifier NOT NULL CONSTRAINT PK_PurchaseOrderLines PRIMARY KEY,
        TenantId        uniqueidentifier NOT NULL,
        PurchaseOrderId uniqueidentifier NOT NULL,
        LineNumber      int NOT NULL,
        ItemCode        nvarchar(60) NOT NULL,
        Description     nvarchar(max) NOT NULL,
        Quantity        decimal(18,3) NOT NULL,
        Unit            nvarchar(20) NOT NULL,
        UnitPrice       decimal(18,2) NOT NULL,
        Total           decimal(18,2) NOT NULL,
        DeliveryDate    datetime2 NULL,
        Revision        nvarchar(max) NULL,
        CreatedAtUtc    datetime2 NOT NULL
    );
    CREATE INDEX IX_PurchaseOrderLines_PurchaseOrderId_LineNumber ON dbo.PurchaseOrderLines (PurchaseOrderId, LineNumber);
END
GO

IF OBJECT_ID('dbo.Projects', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Projects (
        Id                     uniqueidentifier NOT NULL CONSTRAINT PK_Projects PRIMARY KEY,
        TenantId               uniqueidentifier NOT NULL,
        BranchId               uniqueidentifier NOT NULL,
        CustomerId             uniqueidentifier NOT NULL,
        PurchaseOrderId        uniqueidentifier NULL,
        Code                   nvarchar(40) NOT NULL,
        Name                   nvarchar(200) NOT NULL,
        ManagerId              uniqueidentifier NULL,
        StartDate              datetime2 NOT NULL,
        ExpectedCompletionDate datetime2 NOT NULL,
        ActualCompletionDate   datetime2 NULL,
        Quantity               decimal(18,3) NOT NULL,
        Value                  decimal(18,2) NOT NULL,
        Priority               nvarchar(max) NOT NULL,
        Status                 nvarchar(max) NOT NULL,
        ProgressPercent        decimal(5,2) NOT NULL,
        Remarks                nvarchar(max) NULL,
        IsDeleted              bit NOT NULL,
        CreatedBy              uniqueidentifier NOT NULL,
        CreatedAtUtc           datetime2 NOT NULL,
        UpdatedBy              uniqueidentifier NULL,
        UpdatedAtUtc           datetime2 NULL,
        RowVersion             rowversion NOT NULL
    );
    CREATE UNIQUE INDEX IX_Projects_TenantId_Code ON dbo.Projects (TenantId, Code);
END
GO

IF OBJECT_ID('dbo.WorkflowStages', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.WorkflowStages (
        Id               uniqueidentifier NOT NULL CONSTRAINT PK_WorkflowStages PRIMARY KEY,
        TenantId         uniqueidentifier NOT NULL,
        Name             nvarchar(120) NOT NULL,
        Sequence         int NOT NULL,
        DepartmentId     uniqueidentifier NULL,
        RequiresApproval bit NOT NULL,
        Weight           decimal(9,2) NOT NULL,
        IsActive         bit NOT NULL
    );
END
GO

IF OBJECT_ID('dbo.StageDependencies', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.StageDependencies (
        Id              uniqueidentifier NOT NULL CONSTRAINT PK_StageDependencies PRIMARY KEY,
        TenantId        uniqueidentifier NOT NULL,
        StageId         uniqueidentifier NOT NULL,
        DependsOnStageId uniqueidentifier NOT NULL
    );
    CREATE UNIQUE INDEX IX_StageDependencies_StageId_DependsOnStageId
        ON dbo.StageDependencies (StageId, DependsOnStageId);
END
GO

IF OBJECT_ID('dbo.ProjectStages', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProjectStages (
        Id                   uniqueidentifier NOT NULL CONSTRAINT PK_ProjectStages PRIMARY KEY,
        TenantId             uniqueidentifier NOT NULL,
        ProjectId            uniqueidentifier NOT NULL,
        WorkflowStageId      uniqueidentifier NULL,
        Name                 nvarchar(120) NOT NULL,
        Sequence             int NOT NULL,
        DepartmentId         uniqueidentifier NULL,
        AssigneeId           uniqueidentifier NULL,
        StartDate            datetime2 NULL,
        TargetDate           datetime2 NULL,
        ActualCompletionDate datetime2 NULL,
        Status               nvarchar(max) NOT NULL,
        ProgressPercent      decimal(5,2) NOT NULL,
        Remarks              nvarchar(max) NULL,
        RequiresApproval     bit NOT NULL,
        ApprovalGranted      bit NOT NULL,
        RowVersion           rowversion NOT NULL
    );
    CREATE INDEX IX_ProjectStages_ProjectId_Sequence ON dbo.ProjectStages (ProjectId, Sequence);
END
GO

IF OBJECT_ID('dbo.Tasks', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Tasks (
        Id                uniqueidentifier NOT NULL CONSTRAINT PK_Tasks PRIMARY KEY,
        TenantId          uniqueidentifier NOT NULL,
        ProjectId         uniqueidentifier NOT NULL,
        ProjectStageId    uniqueidentifier NULL,
        Title             nvarchar(200) NOT NULL,
        Description       nvarchar(max) NULL,
        AssigneeId        uniqueidentifier NULL,
        DueDate           datetime2 NULL,
        Status            nvarchar(max) NOT NULL,
        ProgressPercent   decimal(5,2) NOT NULL,
        CreatedBy         uniqueidentifier NOT NULL,
        CreatedAtUtc      datetime2 NOT NULL,
        CompletedAtUtc    datetime2 NULL
    );
END
GO

IF OBJECT_ID('dbo.Materials', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Materials (
        Id                uniqueidentifier NOT NULL CONSTRAINT PK_Materials PRIMARY KEY,
        TenantId          uniqueidentifier NOT NULL,
        Code              nvarchar(40) NOT NULL,
        Name              nvarchar(200) NOT NULL,
        Description       nvarchar(max) NULL,
        Category          nvarchar(max) NOT NULL,
        Unit              nvarchar(max) NOT NULL,
        AvailableQuantity decimal(18,3) NOT NULL,
        ReservedQuantity  decimal(18,3) NOT NULL,
        MinimumStock      decimal(18,3) NOT NULL,
        DepartmentId      uniqueidentifier NULL,
        Warehouse         nvarchar(max) NULL,
        SupplierName      nvarchar(max) NULL,
        UnitCost          decimal(18,2) NOT NULL,
        IsDeleted         bit NOT NULL,
        CreatedAtUtc      datetime2 NOT NULL,
        CreatedBy         uniqueidentifier NOT NULL,
        RowVersion        rowversion NOT NULL
    );
    CREATE UNIQUE INDEX IX_Materials_TenantId_Code ON dbo.Materials (TenantId, Code);
    CREATE INDEX IX_Materials_TenantId_DepartmentId ON dbo.Materials (TenantId, DepartmentId);
END
GO

IF OBJECT_ID('dbo.StockMovements', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.StockMovements (
        Id            bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_StockMovements PRIMARY KEY,
        TenantId      uniqueidentifier NOT NULL,
        MaterialId    uniqueidentifier NOT NULL,
        ProjectId     uniqueidentifier NULL,
        MovementType  nvarchar(max) NOT NULL,
        Quantity      decimal(18,3) NOT NULL,
        BalanceAfter  decimal(18,3) NOT NULL,
        Reference     nvarchar(max) NULL,
        Notes         nvarchar(max) NULL,
        CreatedBy     uniqueidentifier NOT NULL,
        CreatedAtUtc  datetime2 NOT NULL
    );
    CREATE INDEX IX_StockMovements_TenantId_CreatedAtUtc ON dbo.StockMovements (TenantId, CreatedAtUtc);
END
GO

IF OBJECT_ID('dbo.Invoices', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Invoices (
        Id             uniqueidentifier NOT NULL CONSTRAINT PK_Invoices PRIMARY KEY,
        TenantId       uniqueidentifier NOT NULL,
        ProjectId      uniqueidentifier NOT NULL,
        CustomerId     uniqueidentifier NOT NULL,
        InvoiceNumber  nvarchar(60) NOT NULL,
        InvoiceDate    datetime2 NOT NULL,
        DueDate        datetime2 NULL,
        Currency       nvarchar(max) NOT NULL,
        SubTotal       decimal(18,2) NOT NULL,
        TaxPercent     decimal(5,2) NOT NULL,
        TaxAmount      decimal(18,2) NOT NULL,
        TotalAmount    decimal(18,2) NOT NULL,
        AmountPaid     decimal(18,2) NOT NULL,
        PaymentStatus  nvarchar(max) NOT NULL,
        Notes          nvarchar(max) NULL,
        IsDeleted      bit NOT NULL,
        CreatedBy      uniqueidentifier NOT NULL,
        CreatedAtUtc   datetime2 NOT NULL
    );
    CREATE UNIQUE INDEX IX_Invoices_TenantId_InvoiceNumber ON dbo.Invoices (TenantId, InvoiceNumber);
END
GO

IF OBJECT_ID('dbo.Dispatches', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Dispatches (
        Id              uniqueidentifier NOT NULL CONSTRAINT PK_Dispatches PRIMARY KEY,
        TenantId        uniqueidentifier NOT NULL,
        ProjectId       uniqueidentifier NOT NULL,
        CustomerId      uniqueidentifier NOT NULL,
        DispatchNumber  nvarchar(60) NOT NULL,
        Quantity        decimal(18,3) NOT NULL,
        DispatchDate    datetime2 NOT NULL,
        TransportMode   nvarchar(max) NULL,
        VehicleNumber   nvarchar(max) NULL,
        TrackingNumber  nvarchar(max) NULL,
        DeliveryAddress nvarchar(max) NULL,
        DeliveryStatus  nvarchar(max) NOT NULL,
        Notes           nvarchar(max) NULL,
        IsDeleted       bit NOT NULL,
        CreatedBy       uniqueidentifier NOT NULL,
        CreatedAtUtc    datetime2 NOT NULL
    );
    CREATE UNIQUE INDEX IX_Dispatches_TenantId_DispatchNumber ON dbo.Dispatches (TenantId, DispatchNumber);
END
GO

IF OBJECT_ID('dbo.Notifications', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Notifications (
        Id           bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY,
        TenantId     uniqueidentifier NOT NULL,
        UserId       uniqueidentifier NOT NULL,
        Title        nvarchar(max) NOT NULL,
        Message      nvarchar(max) NOT NULL,
        Link         nvarchar(max) NULL,
        IsRead       bit NOT NULL,
        CreatedAtUtc datetime2 NOT NULL
    );
    CREATE INDEX IX_Notifications_UserId_IsRead ON dbo.Notifications (UserId, IsRead);
END
GO

IF OBJECT_ID('dbo.ApprovalRequests', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ApprovalRequests (
        Id             uniqueidentifier NOT NULL CONSTRAINT PK_ApprovalRequests PRIMARY KEY,
        TenantId       uniqueidentifier NOT NULL,
        ProjectId      uniqueidentifier NULL,
        EntityType     nvarchar(60) NOT NULL,
        EntityId       uniqueidentifier NOT NULL,
        Title          nvarchar(200) NOT NULL,
        Notes          nvarchar(max) NULL,
        Status         nvarchar(max) NOT NULL,
        RequestedBy    uniqueidentifier NOT NULL,
        RequestedAtUtc datetime2 NOT NULL,
        DecidedBy      uniqueidentifier NULL,
        DecidedAtUtc   datetime2 NULL,
        DecisionNotes  nvarchar(max) NULL
    );
    CREATE INDEX IX_ApprovalRequests_TenantId_Status ON dbo.ApprovalRequests (TenantId, Status);
END
GO

IF OBJECT_ID('dbo.Documents', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Documents (
        Id            uniqueidentifier NOT NULL CONSTRAINT PK_Documents PRIMARY KEY,
        TenantId      uniqueidentifier NOT NULL,
        ProjectId     uniqueidentifier NULL,
        EntityType    nvarchar(max) NOT NULL,
        EntityId      uniqueidentifier NULL,
        FileName      nvarchar(260) NOT NULL,
        StoredPath    nvarchar(500) NOT NULL,
        ContentType   nvarchar(max) NOT NULL,
        SizeBytes     bigint NOT NULL,
        Version       int NOT NULL,
        UploadedBy    uniqueidentifier NOT NULL,
        UploadedAtUtc datetime2 NOT NULL
    );
    CREATE INDEX IX_Documents_TenantId_EntityType_EntityId ON dbo.Documents (TenantId, EntityType, EntityId);
END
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

IF OBJECT_ID('dbo.QualityInspections', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.QualityInspections (
        Id               uniqueidentifier NOT NULL CONSTRAINT PK_QualityInspections PRIMARY KEY,
        TenantId         uniqueidentifier NOT NULL,
        ProjectId        uniqueidentifier NOT NULL,
        ProjectStageId   uniqueidentifier NULL,
        InspectionNumber nvarchar(60) NOT NULL,
        InspectionDate   datetime2 NOT NULL,
        Result           nvarchar(max) NOT NULL,
        Remarks          nvarchar(max) NULL,
        InspectedBy      uniqueidentifier NOT NULL,
        CreatedAtUtc     datetime2 NOT NULL,
        InspectionStage  nvarchar(max) NOT NULL CONSTRAINT DF_QualityInspections_Stage DEFAULT 'InProcess',
        WorkOrderId      uniqueidentifier NULL,
        InspectorId      uniqueidentifier NULL,
        Parameters       nvarchar(max) NULL,
        RequiredSpec     nvarchar(max) NULL,
        ActualMeasurement nvarchar(max) NULL
    );
    CREATE UNIQUE INDEX IX_QualityInspections_TenantId_InspectionNumber
        ON dbo.QualityInspections (TenantId, InspectionNumber);
END
GO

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

PRINT 'ProjectFlow schema created. Next: start the API once to seed permissions, roles and the Super Admin.';
GO
