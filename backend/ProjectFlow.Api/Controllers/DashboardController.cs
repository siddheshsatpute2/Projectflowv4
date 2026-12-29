using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(ProjectFlowDbContext db, ITenantContext tenant, IPermissionService permissions) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        if (tenant.UserId is null) return Unauthorized();
        if (tenant.IsSuperAdmin) return Ok(await PlatformAsync(ct));

        var projects = await db.Projects.AsNoTracking().ToListAsync(ct);
        if (User.IsInRole("BranchAdmin") && !User.IsInRole("CompanyAdmin") && tenant.BranchId is not null)
            projects = projects.Where(p => p.BranchId == tenant.BranchId).ToList();

        var projectIds = projects.Select(p => p.Id).ToList();
        var stages = await db.ProjectStages.AsNoTracking().Where(s => projectIds.Contains(s.ProjectId)).ToListAsync(ct);
        var invoices = await db.Invoices.AsNoTracking().ToListAsync(ct);
        var approvals = await db.ApprovalRequests.AsNoTracking().Where(a => a.Status == "Pending").CountAsync(ct);
        var employees = await db.Users.AsNoTracking().CountAsync(u => !u.IsDeleted && u.IsActive);
        var customers = await db.Customers.AsNoTracking().CountAsync();
        var lowStock = await db.Materials.AsNoTracking().CountAsync(m => m.AvailableQuantity <= m.MinimumStock);
        var today = DateTime.UtcNow;

        var myTasks = await db.Tasks.AsNoTracking().Where(t => t.AssigneeId == tenant.UserId).ToListAsync(ct);
        var personaResult = await BuildPersonaAsync(ct);

        return Ok(new
        {
            scope = User.IsInRole("CompanyAdmin") ? "CompanyAdmin" : User.IsInRole("BranchAdmin") ? "BranchAdmin" : "Employee",
            kpis = new
            {
                totalProjects = projects.Count,
                activeProjects = projects.Count(p => p.Status is "InProgress" or "Approved" or "PendingApproval" or "Draft"),
                completedProjects = projects.Count(p => p.Status == "Completed"),
                delayedProjects = projects.Count(p => p.ExpectedCompletionDate < today && p.Status is not ("Completed" or "Cancelled")),
                pendingApprovals = approvals,
                employees,
                customers,
                lowStockItems = lowStock,
                billedAmount = invoices.Sum(i => i.TotalAmount),
                collectedAmount = invoices.Sum(i => i.AmountPaid),
                outstandingAmount = invoices.Sum(i => i.TotalAmount - i.AmountPaid),
                myOpenTasks = myTasks.Count(t => t.Status is "Open" or "InProgress"),
                myCompletedTasks = myTasks.Count(t => t.Status == "Done")
            },
            projectStatus = projects.GroupBy(p => p.Status).Select(g => new { label = g.Key, value = g.Count() }).ToList(),
            stageProgress = stages.GroupBy(s => s.Status).Select(g => new { label = g.Key, value = g.Count() }).ToList(),
            departmentPerformance = stages
                .Where(s => s.DepartmentId != null)
                .GroupBy(s => s.DepartmentId!.Value)
                .Select(g => new { departmentId = g.Key, avg = Math.Round(g.Average(x => x.ProgressPercent), 1) })
                .ToList(),
            monthlyCompletion = projects
                .Where(p => p.ActualCompletionDate != null)
                .GroupBy(p => new { p.ActualCompletionDate!.Value.Year, p.ActualCompletionDate.Value.Month })
                .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                .Select(g => new { label = $"{g.Key.Month:00}/{g.Key.Year}", value = g.Count() })
                .ToList(),
            billing = new[]
            {
                new { label = "Billed", value = invoices.Sum(i => i.TotalAmount) },
                new { label = "Collected", value = invoices.Sum(i => i.AmountPaid) },
                new { label = "Outstanding", value = invoices.Sum(i => i.TotalAmount - i.AmountPaid) }
            },
            inventoryUsage = await db.StockMovements.AsNoTracking()
                .Where(m => m.MovementType == "Out")
                .GroupBy(m => m.MaterialId)
                .Select(g => new { materialId = g.Key, used = g.Sum(x => x.Quantity) })
                .OrderByDescending(x => x.used).Take(5)
                .Join(db.Materials.AsNoTracking(), x => x.materialId, m => m.Id, (x, m) => new { label = m.Name, value = x.used })
                .ToListAsync(ct),
            recentActivity = await db.AuditLogs.AsNoTracking()
                .OrderByDescending(a => a.TimestampUtc).Take(10)
                .Select(a => new { a.Id, a.ActionType, a.EntityName, a.EntityId, a.Username, a.TimestampUtc })
                .ToListAsync(ct),
            myTasks = myTasks.OrderBy(t => t.DueDate).Take(10).Select(t => new { t.Id, t.Title, t.Status, t.ProgressPercent, t.DueDate }).ToList(),
            persona = personaResult.Persona,
            personaTitle = personaResult.Title,
            personaKpis = personaResult.Kpis
        });
    }

    public record PersonaKpi(string Label, string Value);

    /// <summary>Role-specific workspace: which dashboard a user sees, based on the role and permissions.</summary>
    private async Task<(string Persona, string Title, List<PersonaKpi> Kpis)> BuildPersonaAsync(CancellationToken ct)
    {
        var persona = User.IsInRole("CompanyAdmin") || User.IsInRole("BranchAdmin") || User.IsInRole("DepartmentAdmin")
            ? "Admin"
            : await permissions.HasPermissionAsync("Procurement.Approve", ct) || await permissions.HasPermissionAsync("Procurement.Create", ct)
              || await permissions.HasPermissionAsync("PurchaseOrders.Approve", ct) ? "Purchase"
            : await permissions.HasPermissionAsync("Production.Create", ct) || await permissions.HasPermissionAsync("Production.Edit", ct) ? "Production"
            : await permissions.HasPermissionAsync("Quality.Approve", ct) || await permissions.HasPermissionAsync("Quality.Edit", ct) ? "Quality"
            : await permissions.HasPermissionAsync("Inventory.Manage", ct) || await permissions.HasPermissionAsync("Inventory.Edit", ct) ? "Inventory"
            : await permissions.HasPermissionAsync("Invoices.Create", ct) || await permissions.HasPermissionAsync("Invoices.Edit", ct) ? "Finance"
            : await permissions.HasPermissionAsync("Projects.Edit", ct) || await permissions.HasPermissionAsync("Projects.Assign", ct) ? "Project"
            : "Employee";

        var kpis = new List<PersonaKpi>();
        switch (persona)
        {
            case "Purchase":
            {
                kpis.Add(new("POs pending approval", (await db.PurchaseOrders.AsNoTracking().CountAsync(p => p.ApprovalStatus == "PendingApproval", ct)).ToString()));
                kpis.Add(new("Approved PO value", (await db.PurchaseOrders.AsNoTracking().Where(p => p.ApprovalStatus == "Approved").SumAsync(p => p.Value, ct)).ToString("N0")));
                kpis.Add(new("Open RFQs", (await db.RequestForQuotations.AsNoTracking().CountAsync(r => r.Status == "Open", ct)).ToString()));
                kpis.Add(new("Requisitions awaiting approval", (await db.PurchaseRequisitions.AsNoTracking().CountAsync(r => r.Status == "Submitted", ct)).ToString()));
                break;
            }
            case "Production":
            {
                kpis.Add(new("Work orders in progress", (await db.WorkOrders.AsNoTracking().CountAsync(w => w.Status == "InProgress", ct)).ToString()));
                kpis.Add(new("Paused work orders", (await db.WorkOrders.AsNoTracking().CountAsync(w => w.Status == "Paused", ct)).ToString()));
                kpis.Add(new("Completed work orders", (await db.WorkOrders.AsNoTracking().CountAsync(w => w.Status == "Completed", ct)).ToString()));
                kpis.Add(new("Downtime (minutes)", (await db.WorkOrderOperations.AsNoTracking().SumAsync(o => o.DowntimeMinutes, ct)).ToString()));
                break;
            }
            case "Quality":
            {
                kpis.Add(new("Inspections pending", (await db.QualityInspections.AsNoTracking().CountAsync(i => i.Result == "Pending", ct)).ToString()));
                kpis.Add(new("Inspections failed", (await db.QualityInspections.AsNoTracking().CountAsync(i => i.Result == "Failed", ct)).ToString()));
                kpis.Add(new("Open NCRs", (await db.NonConformances.AsNoTracking().CountAsync(n => n.Status != "Closed", ct)).ToString()));
                break;
            }
            case "Inventory":
            {
                kpis.Add(new("Materials", (await db.Materials.AsNoTracking().CountAsync(ct)).ToString()));
                kpis.Add(new("Low stock items", (await db.Materials.AsNoTracking().CountAsync(m => m.AvailableQuantity <= m.MinimumStock, ct)).ToString()));
                kpis.Add(new("Total stock quantity", (await db.Materials.AsNoTracking().SumAsync(m => m.AvailableQuantity, ct)).ToString("N2")));
                break;
            }
            case "Finance":
            {
                kpis.Add(new("Billed", (await db.Invoices.AsNoTracking().SumAsync(i => i.TotalAmount, ct)).ToString("N0")));
                kpis.Add(new("Collected", (await db.Invoices.AsNoTracking().SumAsync(i => i.AmountPaid, ct)).ToString("N0")));
                kpis.Add(new("Outstanding", (await db.Invoices.AsNoTracking().SumAsync(i => i.TotalAmount - i.AmountPaid, ct)).ToString("N0")));
                kpis.Add(new("Overdue invoices", (await db.Invoices.AsNoTracking().CountAsync(i => i.PaymentStatus == "Overdue", ct)).ToString()));
                break;
            }
            case "Project":
            {
                var today = DateTime.UtcNow;
                kpis.Add(new("Active projects", (await db.Projects.AsNoTracking().CountAsync(p => p.Status == "InProgress", ct)).ToString()));
                kpis.Add(new("Delayed projects", (await db.Projects.AsNoTracking().CountAsync(p => p.ExpectedCompletionDate < today && p.Status != "Completed" && p.Status != "Cancelled", ct)).ToString()));
                kpis.Add(new("Average progress %", (await db.Projects.AsNoTracking().AverageAsync(p => (double)p.ProgressPercent, ct)).ToString("0.0")));
                kpis.Add(new("My open tasks", (await db.Tasks.AsNoTracking().CountAsync(t => t.AssigneeId == tenant.UserId && (t.Status == "Open" || t.Status == "InProgress"), ct)).ToString()));
                break;
            }
            default:
            {
                kpis.Add(new("My open tasks", (await db.Tasks.AsNoTracking().CountAsync(t => t.AssigneeId == tenant.UserId && (t.Status == "Open" || t.Status == "InProgress"), ct)).ToString()));
                kpis.Add(new("My completed tasks", (await db.Tasks.AsNoTracking().CountAsync(t => t.AssigneeId == tenant.UserId && t.Status == "Done", ct)).ToString()));
                break;
            }
        }

        var title = persona switch
        {
            "Admin" => "Administrator workspace",
            "Purchase" => "Purchase workspace",
            "Production" => "Production workspace",
            "Quality" => "Quality workspace",
            "Inventory" => "Inventory workspace",
            "Finance" => "Finance workspace",
            "Project" => "Project workspace",
            _ => "My workspace"
        };

        return (persona, title, kpis);
    }

    private async Task<object> PlatformAsync(CancellationToken ct)
    {
        var superAdminRoleId = await db.Roles.Where(r => r.Name == "SuperAdmin").Select(r => r.Id).FirstOrDefaultAsync(ct);
        var superAdminCount = await db.UserRoles.CountAsync(ur => ur.RoleId == superAdminRoleId);

        var companies = await db.Companies.AsNoTracking().ToListAsync(ct);
        var users = await db.Users.AsNoTracking().CountAsync(u => !u.IsDeleted);
        var projects = await db.Projects.IgnoreQueryFilters().AsNoTracking().CountAsync(p => !p.IsDeleted);
        var activeProjects = await db.Projects.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(p => !p.IsDeleted && p.Status != "Completed" && p.Status != "Cancelled");
        var completed = await db.Projects.IgnoreQueryFilters().AsNoTracking().CountAsync(p => p.Status == "Completed");
        var delayed = await db.Projects.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(p => p.ExpectedCompletionDate < DateTime.UtcNow && p.Status != "Completed" && p.Status != "Cancelled");

        var activeUsers = await db.Users.AsNoTracking().CountAsync(u => !u.IsDeleted && u.IsActive);
        var inactiveUsers = users - activeUsers;

        var adminRoleIds = await db.Roles.Where(r => r.Name == "SuperAdmin" || r.Name == "CompanyAdmin")
            .Select(r => r.Id).ToListAsync(ct);
        var totalAdmins = await db.UserRoles.Where(ur => adminRoleIds.Contains(ur.RoleId)).Select(ur => ur.UserId).Distinct().CountAsync(ct);

        var totalCustomers = await db.Customers.IgnoreQueryFilters().AsNoTracking().CountAsync(c => !c.IsDeleted);
        var pendingApprovals = await db.ApprovalRequests.IgnoreQueryFilters().AsNoTracking().CountAsync(a => a.Status == "Pending");

        var since = DateTime.UtcNow.AddHours(-24);
        var securityAlerts = await db.LoginHistories.AsNoTracking().CountAsync(l => !l.Success && l.TimestampUtc >= since);

        var recentLogins = await db.LoginHistories.AsNoTracking().OrderByDescending(l => l.TimestampUtc).Take(10)
            .Select(l => new { l.Username, l.Success, l.TimestampUtc, l.IpAddress }).ToListAsync(ct);

        var companyPerformance = companies.Select(c => new
        {
            label = c.Name,
            value = db.Projects.IgnoreQueryFilters().Count(p => p.TenantId == c.Id && !p.IsDeleted)
        }).ToList();

        return new
        {
            scope = "SuperAdmin",
            kpis = new
            {
                totalSuperAdmins = superAdminCount,
                totalCompanies = companies.Count,
                activeCompanies = companies.Count(c => c.IsActive && !c.IsSuspended),
                suspendedCompanies = companies.Count(c => c.IsSuspended),
                totalUsers = users,
                activeUsers,
                inactiveUsers,
                totalAdmins,
                totalCustomers,
                totalProjects = projects,
                activeProjects,
                completedProjects = completed,
                delayedProjects = delayed,
                pendingApprovals,
                securityAlerts
            },
            projectStatus = await db.Projects.IgnoreQueryFilters().AsNoTracking()
                .GroupBy(p => p.Status).Select(g => new { label = g.Key, value = g.Count() }).ToListAsync(ct),
            companyPerformance,
            recentLogins,
            recentActivity = await db.AuditLogs.AsNoTracking().OrderByDescending(a => a.TimestampUtc).Take(10)
                .Select(a => new { a.Id, a.ActionType, a.EntityName, a.EntityId, a.Username, a.TimestampUtc }).ToListAsync(ct)
        };
    }
}
