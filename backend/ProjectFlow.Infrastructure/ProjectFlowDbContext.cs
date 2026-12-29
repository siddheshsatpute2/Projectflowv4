using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Infrastructure;

public class ProjectFlowDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    private readonly Guid _tenantId;

    public ProjectFlowDbContext(DbContextOptions<ProjectFlowDbContext> options, ITenantContext? tenant = null)
        : base(options)
    {
        _tenantId = tenant?.TenantId ?? Guid.Empty;
    }

    /// <summary>Tenant used by the global query filters. Guid.Empty for anonymous / Super Admin requests.</summary>
    public Guid CurrentTenantId => _tenantId;

    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<LoginHistory> LoginHistories => Set<LoginHistory>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderRevision> PurchaseOrderRevisions => Set<PurchaseOrderRevision>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<WorkflowStage> WorkflowStages => Set<WorkflowStage>();
    public DbSet<StageDependency> StageDependencies => Set<StageDependency>();
    public DbSet<ProjectStage> ProjectStages => Set<ProjectStage>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Dispatch> Dispatches => Set<Dispatch>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ApprovalRequest> ApprovalRequests => Set<ApprovalRequest>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<QualityInspection> QualityInspections => Set<QualityInspection>();
    public DbSet<NonConformance> NonConformances => Set<NonConformance>();
    public DbSet<PurchaseRequisition> PurchaseRequisitions => Set<PurchaseRequisition>();
    public DbSet<RequisitionLine> RequisitionLines => Set<RequisitionLine>();
    public DbSet<RequestForQuotation> RequestForQuotations => Set<RequestForQuotation>();
    public DbSet<SupplierQuotation> SupplierQuotations => Set<SupplierQuotation>();
    public DbSet<GoodsReceiptNote> GoodsReceiptNotes => Set<GoodsReceiptNote>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ProjectPlan> ProjectPlans => Set<ProjectPlan>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<DesignDrawing> DesignDrawings => Set<DesignDrawing>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<WorkOrderOperation> WorkOrderOperations => Set<WorkOrderOperation>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // ---- Tenant-less (platform level) ------------------------------------------------
        b.Entity<Company>(e =>
        {
            e.ToTable("Companies");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<Permission>(e =>
        {
            e.ToTable("Permissions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Module).HasMaxLength(60).IsRequired();
            e.Property(x => x.Action).HasMaxLength(40).IsRequired();
            e.Ignore(x => x.Name);
            e.HasIndex(x => new { x.Module, x.Action }).IsUnique();
        });

        b.Entity<RolePermission>(e =>
        {
            e.ToTable("RolePermissions");
            e.HasKey(x => new { x.RoleId, x.PermissionId });
        });

        b.Entity<LoginHistory>(e =>
        {
            e.ToTable("LoginHistory");
            e.HasKey(x => x.Id);
            e.Property(x => x.Username).HasMaxLength(256);
            e.HasIndex(x => new { x.UserId, x.TimestampUtc });
        });

        b.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.ActionType).HasMaxLength(40);
            e.Property(x => x.EntityName).HasMaxLength(100);
            e.Property(x => x.Source).HasMaxLength(40);
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.HasIndex(x => new { x.TenantId, x.TimestampUtc });
        });

        // ---- Tenant owned ----------------------------------------------------------------
        b.Entity<Branch>(e =>
        {
            e.ToTable("Branches");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == _tenantId);
        });

        b.Entity<Department>(e =>
        {
            e.ToTable("Departments");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == _tenantId);
        });

        b.Entity<UserPermission>(e =>
        {
            e.ToTable("UserPermissions");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.UserId, x.PermissionId }).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<RefreshToken>(e =>
        {
            e.ToTable("RefreshTokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<Customer>(e =>
        {
            e.ToTable("Customers");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Email).HasMaxLength(320);
            e.Property(x => x.Phone).HasMaxLength(40);
            e.Property(x => x.Gstin).HasMaxLength(20);
            e.Property(x => x.Country).HasMaxLength(80);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == _tenantId);
        });

        b.Entity<PurchaseOrder>(e =>
        {
            e.ToTable("PurchaseOrders");
            e.HasKey(x => x.Id);
            e.Property(x => x.PoNumber).HasMaxLength(60).IsRequired();
            e.Property(x => x.ProjectName).HasMaxLength(200);
            e.Property(x => x.Currency).HasMaxLength(10);
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.Value).HasPrecision(18, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.PoNumber }).IsUnique();
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == _tenantId);
        });

        b.Entity<PurchaseOrderRevision>(e =>
        {
            e.ToTable("PurchaseOrderRevisions");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.PurchaseOrderId, x.RevisionNumber }).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<Project>(e =>
        {
            e.ToTable("Projects");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.Value).HasPrecision(18, 2);
            e.Property(x => x.ProgressPercent).HasPrecision(5, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == _tenantId);
        });

        b.Entity<WorkflowStage>(e =>
        {
            e.ToTable("WorkflowStages");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Weight).HasPrecision(9, 2);
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<StageDependency>(e =>
        {
            e.ToTable("StageDependencies");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.StageId, x.DependsOnStageId }).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<ProjectStage>(e =>
        {
            e.ToTable("ProjectStages");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.ProgressPercent).HasPrecision(5, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.ProjectId, x.Sequence });
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<TaskItem>(e =>
        {
            e.ToTable("Tasks");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.ProgressPercent).HasPrecision(5, 2);
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<Material>(e =>
        {
            e.ToTable("Materials");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.AvailableQuantity).HasPrecision(18, 3);
            e.Property(x => x.ReservedQuantity).HasPrecision(18, 3);
            e.Property(x => x.MinimumStock).HasPrecision(18, 3);
            e.Property(x => x.UnitCost).HasPrecision(18, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.DepartmentId });
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == _tenantId);
        });

        b.Entity<StockMovement>(e =>
        {
            e.ToTable("StockMovements");
            e.HasKey(x => x.Id);
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.BalanceAfter).HasPrecision(18, 3);
            e.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<Invoice>(e =>
        {
            e.ToTable("Invoices");
            e.HasKey(x => x.Id);
            e.Property(x => x.InvoiceNumber).HasMaxLength(60).IsRequired();
            e.Property(x => x.SubTotal).HasPrecision(18, 2);
            e.Property(x => x.TaxPercent).HasPrecision(5, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.Property(x => x.AmountPaid).HasPrecision(18, 2);
            e.HasIndex(x => new { x.TenantId, x.InvoiceNumber }).IsUnique();
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == _tenantId);
        });

        b.Entity<Dispatch>(e =>
        {
            e.ToTable("Dispatches");
            e.HasKey(x => x.Id);
            e.Property(x => x.DispatchNumber).HasMaxLength(60).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.HasIndex(x => new { x.TenantId, x.DispatchNumber }).IsUnique();
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == _tenantId);
        });

        b.Entity<Notification>(e =>
        {
            e.ToTable("Notifications");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.UserId, x.IsRead });
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<ApprovalRequest>(e =>
        {
            e.ToTable("ApprovalRequests");
            e.HasKey(x => x.Id);
            e.Property(x => x.EntityType).HasMaxLength(60).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.Status });
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<Document>(e =>
        {
            e.ToTable("Documents");
            e.HasKey(x => x.Id);
            e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.StoredPath).HasMaxLength(500).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId });
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<QualityInspection>(e =>
        {
            e.ToTable("QualityInspections");
            e.HasKey(x => x.Id);
            e.Property(x => x.InspectionNumber).HasMaxLength(60).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.InspectionNumber }).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<SystemSetting>(e =>
        {
            e.ToTable("SystemSettings");
            e.HasKey(x => x.Id);
            e.Property(x => x.Key).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.Key }).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<PurchaseRequisition>(e =>
        {
            e.ToTable("PurchaseRequisitions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<RequisitionLine>(e =>
        {
            e.ToTable("RequisitionLines");
            e.HasKey(x => x.Id);
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.EstimatedPrice).HasPrecision(18, 2);
            e.HasIndex(x => new { x.RequisitionId, x.LineNumber });
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<RequestForQuotation>(e =>
        {
            e.ToTable("RequestForQuotations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<SupplierQuotation>(e =>
        {
            e.ToTable("SupplierQuotations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasIndex(x => x.RfqId);
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<GoodsReceiptNote>(e =>
        {
            e.ToTable("GoodsReceiptNotes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<NonConformance>(e =>
        {
            e.ToTable("NonConformances");
            e.HasKey(x => x.Id);
            e.Property(x => x.NcrNumber).HasMaxLength(60).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.NcrNumber }).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<WorkOrder>(e =>
        {
            e.ToTable("WorkOrders");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Product).HasMaxLength(200).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<WorkOrderOperation>(e =>
        {
            e.ToTable("WorkOrderOperations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.PlannedQuantity).HasPrecision(18, 3);
            e.Property(x => x.CompletedQuantity).HasPrecision(18, 3);
            e.Property(x => x.RejectedQuantity).HasPrecision(18, 3);
            e.HasIndex(x => new { x.WorkOrderId, x.Sequence });
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<DesignDrawing>(e =>
        {
            e.ToTable("DesignDrawings");
            e.HasKey(x => x.Id);
            e.Property(x => x.DrawingNumber).HasMaxLength(80).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.ProjectId, x.DrawingNumber, x.Revision }).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<Vendor>(e =>
        {
            e.ToTable("Vendors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.Property(x => x.Rating).HasPrecision(3, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            e.HasQueryFilter(x => !x.IsDeleted && x.TenantId == _tenantId);
        });

        b.Entity<PurchaseOrderLine>(e =>
        {
            e.ToTable("PurchaseOrderLines");
            e.HasKey(x => x.Id);
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.HasIndex(x => new { x.PurchaseOrderId, x.LineNumber });
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        b.Entity<ProjectPlan>(e =>
        {
            e.ToTable("ProjectPlans");
            e.HasKey(x => x.Id);
            e.Property(x => x.WeightagePercent).HasPrecision(5, 2);
            e.Property(x => x.CriticalPercent).HasPrecision(5, 2);
            e.Property(x => x.EstimatedHours).HasPrecision(9, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => x.ProjectId).IsUnique();
            e.HasQueryFilter(x => x.TenantId == _tenantId);
        });

        // ApplicationUser has no query filter: login must find a user before any tenant claim exists.
        b.Entity<ApplicationUser>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(200);
            e.HasIndex(x => new { x.TenantId, x.BranchId });
        });
    }
}
