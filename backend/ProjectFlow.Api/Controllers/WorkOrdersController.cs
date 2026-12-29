using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

/// <summary>
/// Production work orders: work order status (start / pause / resume / complete) and the
/// operations inside it (machine, operator, completed / rejected quantity, downtime).
/// </summary>
[ApiController]
[Route("api/work-orders")]
public class WorkOrdersController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit, SettingsService settings) : ControllerBase
{
    public record WorkOrderInput(
        Guid ProjectId, string Product, decimal Quantity, Guid? DepartmentId, Guid? SupervisorId,
        DateTime? PlannedStartDate, DateTime? PlannedCompletionDate, string? Remarks);

    public record OperationInput(string Name, string? MachineCode, Guid? OperatorId, decimal PlannedQuantity, string? Remarks);

    public record OperationUpdate(
        decimal? CompletedQuantity, decimal? RejectedQuantity, DateTime? StartTime, DateTime? EndTime,
        int? DowntimeMinutes, string? Status, string? Remarks);

    [HttpGet]
    [HasPermission("Production.View")]
    public async Task<IActionResult> List([FromQuery] Guid? projectId, [FromQuery] string? search, CancellationToken ct = default)
    {
        var query = db.WorkOrders.AsNoTracking().AsQueryable();
        if (projectId is not null) query = query.Where(w => w.ProjectId == projectId);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(w => w.Number.Contains(search) || w.Product.Contains(search));

        var orders = await query.OrderByDescending(w => w.CreatedAtUtc).Take(200).ToListAsync(ct);
        var projectIds = orders.Select(w => w.ProjectId).Distinct().ToList();
        var projects = await db.Projects.AsNoTracking().Where(p => projectIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Code, p.Name }).ToListAsync(ct);

        return Ok(orders.Select(w => new
        {
            w.Id, w.ProjectId, w.Number, w.Product, w.Quantity, w.Status,
            w.PlannedStartDate, w.PlannedCompletionDate, w.ActualStartDate, w.ActualCompletionDate,
            projectName = projects.FirstOrDefault(p => p.Id == w.ProjectId)?.Name,
            projectCode = projects.FirstOrDefault(p => p.Id == w.ProjectId)?.Code
        }));
    }

    [HttpGet("{id:guid}")]
    [HasPermission("Production.View")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var order = await db.WorkOrders.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, ct);
        if (order is null) return NotFound();
        var operations = await db.WorkOrderOperations.AsNoTracking()
            .Where(o => o.WorkOrderId == id).OrderBy(o => o.Sequence).ToListAsync(ct);
        return Ok(new { workOrder = order, operations });
    }

    [HttpPost]
    [HasPermission("Production.Create")]
    public async Task<IActionResult> Create(WorkOrderInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (!await db.Projects.AnyAsync(p => p.Id == input.ProjectId, ct)) return BadRequest(new { message = "Project not found." });
        if (string.IsNullOrWhiteSpace(input.Product)) return BadRequest(new { message = "Product is required." });
        if (input.Quantity <= 0) return BadRequest(new { message = "Quantity must be greater than zero." });

        var prefix = await settings.GetAsync(tenant.TenantId, "Numbering.WorkOrder", "WO", ct);
        var count = await db.WorkOrders.IgnoreQueryFilters().CountAsync(w => w.TenantId == tenant.TenantId, ct);
        var number = $"{prefix}-{count + 1:0000}";
        while (await db.WorkOrders.IgnoreQueryFilters().AnyAsync(w => w.TenantId == tenant.TenantId && w.Number == number, ct))
            number = $"{prefix}-{++count + 1:0000}";

        var order = new WorkOrder
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.TenantId.Value,
            ProjectId = input.ProjectId,
            Number = number,
            Product = input.Product.Trim(),
            Quantity = input.Quantity,
            DepartmentId = input.DepartmentId,
            SupervisorId = input.SupervisorId,
            PlannedStartDate = input.PlannedStartDate,
            PlannedCompletionDate = input.PlannedCompletionDate,
            Remarks = input.Remarks,
            Status = "Draft",
            CreatedBy = tenant.UserId.Value,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.WorkOrders.Add(order);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "WorkOrder", order.Id.ToString(), null,
            new { order.Number, order.Product, order.Quantity }, ct);

        return Ok(order);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Production.Edit")]
    public async Task<IActionResult> Update(Guid id, WorkOrderInput input, CancellationToken ct)
    {
        var order = await db.WorkOrders.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (order is null) return NotFound();
        if (order.Status is "Completed" or "Cancelled")
            return Conflict(new { message = $"A {order.Status} work order cannot be edited." });

        order.Product = input.Product?.Trim() ?? order.Product;
        order.Quantity = input.Quantity > 0 ? input.Quantity : order.Quantity;
        order.DepartmentId = input.DepartmentId;
        order.SupervisorId = input.SupervisorId;
        order.PlannedStartDate = input.PlannedStartDate;
        order.PlannedCompletionDate = input.PlannedCompletionDate;
        order.Remarks = input.Remarks;
        order.UpdatedBy = tenant.UserId;
        order.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "WorkOrder", order.Id.ToString(), null,
            new { order.Product, order.Quantity, order.Status }, ct);
        return Ok(order);
    }

    [HttpPost("{id:guid}/start")]
    [HasPermission("Production.Edit")]
    public Task<IActionResult> Start(Guid id, CancellationToken ct) => ChangeStatusAsync(id, "InProgress", "InProgress", ct);

    [HttpPost("{id:guid}/pause")]
    [HasPermission("Production.Edit")]
    public Task<IActionResult> Pause(Guid id, CancellationToken ct) => ChangeStatusAsync(id, "InProgress", "Paused", ct);

    [HttpPost("{id:guid}/resume")]
    [HasPermission("Production.Edit")]
    public Task<IActionResult> Resume(Guid id, CancellationToken ct) => ChangeStatusAsync(id, "Paused", "InProgress", ct);

    [HttpPost("{id:guid}/complete")]
    [HasPermission("Production.Edit")]
    public Task<IActionResult> Complete(Guid id, CancellationToken ct) => ChangeStatusAsync(id, "InProgress", "Completed", ct);

    private async Task<IActionResult> ChangeStatusAsync(Guid id, string from, string to, CancellationToken ct)
    {
        var order = await db.WorkOrders.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (order is null) return NotFound();
        if (order.Status != from)
            return Conflict(new { message = $"The work order is {order.Status}; it must be {from} for this action." });

        order.Status = to;
        if (to == "InProgress" && order.ActualStartDate is null) order.ActualStartDate = DateTime.UtcNow;
        if (to == "Completed") order.ActualCompletionDate = DateTime.UtcNow;
        order.UpdatedBy = tenant.UserId;
        order.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "WorkOrder", order.Id.ToString(), new { status = from }, new { order.Status }, ct);
        return Ok(new { order.Id, order.Status });
    }

    [HttpPost("{id:guid}/operations")]
    [HasPermission("Production.Create")]
    public async Task<IActionResult> AddOperation(Guid id, OperationInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null) return Unauthorized();
        var order = await db.WorkOrders.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, ct);
        if (order is null) return NotFound();
        if (string.IsNullOrWhiteSpace(input.Name)) return BadRequest(new { message = "Operation name is required." });

        var nextSequence = (await db.WorkOrderOperations.Where(o => o.WorkOrderId == id)
            .MaxAsync(o => (int?)o.Sequence, ct) ?? 0) + 1;

        var op = new WorkOrderOperation
        {
            Id = Guid.NewGuid(),
            TenantId = order.TenantId,
            WorkOrderId = id,
            Sequence = nextSequence,
            Name = input.Name.Trim(),
            MachineCode = input.MachineCode,
            OperatorId = input.OperatorId,
            PlannedQuantity = input.PlannedQuantity > 0 ? input.PlannedQuantity : order.Quantity,
            Status = "Pending",
            Remarks = input.Remarks
        };

        db.WorkOrderOperations.Add(op);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("CREATE", "WorkOrderOperation", op.Id.ToString(), null,
            new { op.Name, op.PlannedQuantity }, ct);
        return Ok(op);
    }

    [HttpPut("{id:guid}/operations/{opId:guid}")]
    [HasPermission("Production.Edit")]
    public async Task<IActionResult> UpdateOperation(Guid id, Guid opId, OperationUpdate input, CancellationToken ct)
    {
        var op = await db.WorkOrderOperations.FirstOrDefaultAsync(o => o.Id == opId && o.WorkOrderId == id, ct);
        if (op is null) return NotFound();

        if (input.CompletedQuantity is not null) op.CompletedQuantity = Math.Max(0, input.CompletedQuantity.Value);
        if (input.RejectedQuantity is not null) op.RejectedQuantity = Math.Max(0, input.RejectedQuantity.Value);
        if (input.StartTime is not null) op.StartTime = input.StartTime;
        if (input.EndTime is not null) op.EndTime = input.EndTime;
        if (input.DowntimeMinutes is not null) op.DowntimeMinutes = Math.Max(0, input.DowntimeMinutes.Value);
        if (!string.IsNullOrWhiteSpace(input.Status)) op.Status = input.Status!;
        if (input.Remarks is not null) op.Remarks = input.Remarks;

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "WorkOrderOperation", op.Id.ToString(), null,
            new { op.CompletedQuantity, op.RejectedQuantity, op.Status, op.DowntimeMinutes }, ct);

        return Ok(op);
    }
}
