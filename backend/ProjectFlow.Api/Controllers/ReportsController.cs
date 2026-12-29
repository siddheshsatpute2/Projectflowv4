using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

/// <summary>Reports with date filters — the frontend exports the rows to CSV.</summary>
[ApiController]
[Route("api/reports")]
public class ReportsController(ProjectFlowDbContext db, ITenantContext tenant) : ControllerBase
{
    public record ProjectRow(Guid Id, string Code, string Name, string Customer, string Status, int ProgressPercent,
        DateTime? StartDate, DateTime? ExpectedCompletionDate, DateTime? ActualCompletionDate, decimal Value);

    public record PoRow(Guid Id, string PoNumber, string Customer, string ProjectName, DateTime PoDate,
        DateTime? DeliveryDate, decimal Value, string ApprovalStatus);

    public record BillingRow(Guid Id, string InvoiceNumber, string Customer, string Project, DateTime InvoiceDate,
        DateTime? DueDate, decimal TotalAmount, decimal AmountPaid, decimal Outstanding, string PaymentStatus);

    public record QualityRow(Guid Id, string InspectionNumber, string Project, DateTime InspectionDate, string Stage, string Result);

    private static bool InRange(DateTime date, DateTime? from, DateTime? to)
        => (from is null || date >= from) && (to is null || date <= to);

    [HttpGet("projects")]
    [HasPermission("Reports.View")]
    public async Task<IActionResult> Projects([FromQuery] string? status, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var query = db.Projects.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(p => p.Status == status);

        var projects = await query.OrderByDescending(p => p.CreatedAtUtc).Take(1000).ToListAsync(ct);
        projects = projects.Where(p => InRange(p.CreatedAtUtc, from, to)).ToList();
        var customers = await CustomerNamesAsync(projects.Select(p => p.CustomerId), ct);

        var rows = projects.Select(p => new ProjectRow(p.Id, p.Code, p.Name, customers.GetValueOrDefault(p.CustomerId, ""),
            p.Status, p.ProgressPercent, p.StartDate, p.ExpectedCompletionDate, p.ActualCompletionDate, p.Value)).ToList();

        return Ok(new
        {
            rows,
            summary = new
            {
                count = rows.Count,
                totalValue = rows.Sum(r => r.Value),
                avgProgress = rows.Count == 0 ? 0 : Math.Round(rows.Average(r => r.ProgressPercent), 1),
                completed = rows.Count(r => r.Status == "Completed")
            }
        });
    }

    [HttpGet("purchase-orders")]
    [HasPermission("Reports.View")]
    public async Task<IActionResult> PurchaseOrders([FromQuery] string? status, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var query = db.PurchaseOrders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(p => p.ApprovalStatus == status);

        var orders = await query.OrderByDescending(p => p.PoDate).Take(1000).ToListAsync(ct);
        orders = orders.Where(p => InRange(p.PoDate, from, to)).ToList();
        var customers = await CustomerNamesAsync(orders.Select(p => p.CustomerId), ct);

        var rows = orders.Select(p => new PoRow(p.Id, p.PoNumber, customers.GetValueOrDefault(p.CustomerId, ""), p.ProjectName,
            p.PoDate, p.DeliveryDate, p.Value, p.ApprovalStatus)).ToList();

        return Ok(new
        {
            rows,
            summary = new
            {
                count = rows.Count,
                totalValue = rows.Sum(r => r.Value),
                approved = rows.Count(r => r.ApprovalStatus == "Approved"),
                pending = rows.Count(r => r.ApprovalStatus == "PendingApproval")
            }
        });
    }

    [HttpGet("billing")]
    [HasPermission("Reports.View")]
    public async Task<IActionResult> Billing([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var invoices = await db.Invoices.AsNoTracking().OrderByDescending(i => i.InvoiceDate).Take(1000).ToListAsync(ct);
        invoices = invoices.Where(i => InRange(i.InvoiceDate, from, to)).ToList();

        var customers = await CustomerNamesAsync(invoices.Select(i => i.CustomerId), ct);
        var projectIds = invoices.Select(i => i.ProjectId).Distinct().ToList();
        var projects = await db.Projects.AsNoTracking().Where(p => projectIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name }).ToListAsync(ct);

        var rows = invoices.Select(i => new BillingRow(i.Id, i.InvoiceNumber, customers.GetValueOrDefault(i.CustomerId, ""),
            projects.FirstOrDefault(p => p.Id == i.ProjectId)?.Name ?? "", i.InvoiceDate, i.DueDate,
            i.TotalAmount, i.AmountPaid, i.TotalAmount - i.AmountPaid, i.PaymentStatus)).ToList();

        return Ok(new
        {
            rows,
            summary = new
            {
                count = rows.Count,
                billed = rows.Sum(r => r.TotalAmount),
                collected = rows.Sum(r => r.AmountPaid),
                outstanding = rows.Sum(r => r.Outstanding)
            }
        });
    }

    [HttpGet("quality")]
    [HasPermission("Reports.View")]
    public async Task<IActionResult> Quality([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var inspections = await db.QualityInspections.AsNoTracking().OrderByDescending(i => i.InspectionDate).Take(1000).ToListAsync(ct);
        inspections = inspections.Where(i => InRange(i.InspectionDate, from, to)).ToList();

        var projectIds = inspections.Select(i => i.ProjectId).Distinct().ToList();
        var projects = await db.Projects.AsNoTracking().Where(p => projectIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name }).ToListAsync(ct);

        var rows = inspections.Select(i => new QualityRow(i.Id, i.InspectionNumber,
            projects.FirstOrDefault(p => p.Id == i.ProjectId)?.Name ?? "", i.InspectionDate, i.InspectionStage, i.Result)).ToList();

        return Ok(new
        {
            rows,
            summary = new
            {
                count = rows.Count,
                passed = rows.Count(r => r.Result == "Passed"),
                failed = rows.Count(r => r.Result == "Failed"),
                pending = rows.Count(r => r.Result == "Pending")
            }
        });
    }

    private async Task<Dictionary<Guid, string>> CustomerNamesAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        return await db.Customers.AsNoTracking().Where(c => list.Contains(c.Id))
            .Select(c => new { c.Id, c.Name }).ToDictionaryAsync(c => c.Id, c => c.Name, ct);
    }
}
