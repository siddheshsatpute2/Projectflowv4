using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(ProjectFlowDbContext db, ITenantContext tenant) : ControllerBase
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
            myTasks = myTasks.OrderBy(t => t.DueDate).Take(10).Select(t => new { t.Id, t.Title, t.Status, t.ProgressPercent, t.DueDate }).ToList()
        });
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
