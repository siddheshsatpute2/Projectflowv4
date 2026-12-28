using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/materials")]
public class MaterialsController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    public record MaterialInput(string Code, string Name, string? Description, string Category, string Unit,
        decimal MinimumStock, string? Warehouse, string? SupplierName, decimal UnitCost, Guid? DepartmentId);

    public record MovementInput(string MovementType, decimal Quantity, Guid? ProjectId, string? Reference, string? Notes);

    [HttpGet]
    [HasPermission("Inventory.View")]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] bool lowStock = false, CancellationToken ct = default)
    {
        var query = db.Materials.AsNoTracking().AsQueryable();
        if (tenant.IsDepartmentScoped && tenant.DepartmentId is not null)
        {
            var departmentId = tenant.DepartmentId.Value;
            query = query.Where(m => m.DepartmentId == departmentId || m.DepartmentId == null);
        }
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(m => m.Code.Contains(search) || m.Name.Contains(search) || m.Category.Contains(search));
        if (lowStock) query = query.Where(m => m.AvailableQuantity <= m.MinimumStock);

        return Ok(await query.OrderBy(m => m.Name).ToListAsync(ct));
    }

    [HttpPost]
    [HasPermission("Inventory.Create")]
    public async Task<IActionResult> Create(MaterialInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.Code) || string.IsNullOrWhiteSpace(input.Name))
            return BadRequest(new { message = "Material code and name are required." });

        var code = input.Code.Trim().ToUpperInvariant();
        if (await db.Materials.AnyAsync(m => m.Code == code, ct))
            return Conflict(new { message = "A material with this code already exists." });

        var material = new Material
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, Code = code, Name = input.Name.Trim(),
            Description = input.Description, Category = input.Category ?? string.Empty,
            Unit = string.IsNullOrWhiteSpace(input.Unit) ? "Nos" : input.Unit!,
            MinimumStock = input.MinimumStock, Warehouse = input.Warehouse, SupplierName = input.SupplierName,
            UnitCost = input.UnitCost, DepartmentId = input.DepartmentId ?? tenant.DepartmentId,
            AvailableQuantity = 0, ReservedQuantity = 0,
            CreatedAtUtc = DateTime.UtcNow, CreatedBy = tenant.UserId.Value
        };
        db.Materials.Add(material);
        await audit.WriteAsync("CREATE", "Material", material.Id.ToString(), null, new { material.Code, material.Name, material.MinimumStock }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(material);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Inventory.Edit")]
    public async Task<IActionResult> Update(Guid id, MaterialInput input, CancellationToken ct)
    {
        var material = await db.Materials.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (material is null) return NotFound();

        var old = new { material.Name, material.Category, material.MinimumStock, material.Warehouse, material.SupplierName, material.UnitCost };
        material.Name = input.Name.Trim();
        material.Description = input.Description;
        material.Category = input.Category ?? material.Category;
        material.Unit = string.IsNullOrWhiteSpace(input.Unit) ? material.Unit : input.Unit!;
        material.MinimumStock = input.MinimumStock;
        material.Warehouse = input.Warehouse;
        material.SupplierName = input.SupplierName;
        material.UnitCost = input.UnitCost;
        material.DepartmentId = input.DepartmentId ?? material.DepartmentId;

        await audit.WriteAsync("UPDATE", "Material", id.ToString(), old, new { material.Name, material.Category, material.MinimumStock, material.Warehouse, material.SupplierName, material.UnitCost }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(material);
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("Inventory.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var material = await db.Materials.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (material is null) return NotFound();
        material.IsDeleted = true;
        await audit.WriteAsync("DELETE", "Material", id.ToString(), null, new { material.Code, material.Name }, ct);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/movements")]
    [HasPermission("Inventory.View")]
    public async Task<IActionResult> Movements(Guid id, CancellationToken ct)
        => Ok(await db.StockMovements.AsNoTracking().Where(m => m.MaterialId == id).OrderByDescending(m => m.Id).Take(200).ToListAsync(ct));

    [HttpPost("{id:guid}/movements")]
    [HasPermission("Inventory.Manage")]
    public async Task<IActionResult> AddMovement(Guid id, MovementInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        var material = await db.Materials.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (material is null) return NotFound();
        if (input.Quantity <= 0 && input.MovementType != "Adjustment")
            return BadRequest(new { message = "Quantity must be greater than zero." });

        var type = input.MovementType;
        var balance = material.AvailableQuantity;

        switch (type)
        {
            case "In":
            case "Return":
                balance += input.Quantity;
                break;
            case "Out":
                if (material.AvailableQuantity < input.Quantity)
                    return Conflict(new { message = $"Insufficient stock. Available: {material.AvailableQuantity} {material.Unit}." });
                balance -= input.Quantity;
                break;
            case "Adjustment":
                balance = input.Quantity;
                break;
            default:
                return BadRequest(new { message = "Movement type must be In, Out, Return or Adjustment." });
        }

        var oldBalance = material.AvailableQuantity;
        material.AvailableQuantity = balance;

        var movement = new StockMovement
        {
            TenantId = tenant.TenantId.Value, MaterialId = material.Id, ProjectId = input.ProjectId,
            MovementType = type, Quantity = input.Quantity, BalanceAfter = balance,
            Reference = input.Reference, Notes = input.Notes,
            CreatedBy = tenant.UserId.Value, CreatedAtUtc = DateTime.UtcNow
        };
        db.StockMovements.Add(movement);
        await audit.WriteAsync("UPDATE", "Material", material.Id.ToString(),
            new { AvailableQuantity = oldBalance }, new { AvailableQuantity = balance, type, input.Quantity, input.ProjectId }, ct);

        if (balance <= material.MinimumStock)
        {
            var admins = await GetTenantAdminIdsAsync(tenant.TenantId.Value, ct);
            foreach (var adminId in admins)
            {
                db.Notifications.Add(new Notification
                {
                    TenantId = tenant.TenantId.Value, UserId = adminId,
                    Title = "Low stock alert",
                    Message = $"{material.Name} ({material.Code}) is at {balance} {material.Unit} — minimum is {material.MinimumStock}.",
                    Link = "/inventory", CreatedAtUtc = DateTime.UtcNow
                });
            }
        }

        await db.SaveChangesAsync(ct);
        return Ok(new { movement.Id, movement.BalanceAfter, material.AvailableQuantity });
    }

    private async Task<List<Guid>> GetTenantAdminIdsAsync(Guid tenantId, CancellationToken ct)
    {
        var roleIds = await db.Roles.Where(r => r.Name == "CompanyAdmin" || r.Name == "BranchAdmin").Select(r => r.Id).ToListAsync(ct);
        var userIds = await db.UserRoles.Where(ur => roleIds.Contains(ur.RoleId)).Select(ur => ur.UserId).ToListAsync(ct);
        return await db.Users.Where(u => userIds.Contains(u.Id) && u.TenantId == tenantId && u.IsActive && !u.IsDeleted)
            .Select(u => u.Id).ToListAsync(ct);
    }
}

[ApiController]
[Route("api/stock-movements")]
public class StockMovementsController(ProjectFlowDbContext db) : ControllerBase
{
    [HttpGet]
    [HasPermission("Inventory.View")]
    public async Task<IActionResult> List([FromQuery] Guid? projectId, [FromQuery] Guid? materialId, CancellationToken ct)
    {
        var query = db.StockMovements.AsNoTracking().AsQueryable();
        if (projectId is not null) query = query.Where(m => m.ProjectId == projectId);
        if (materialId is not null) query = query.Where(m => m.MaterialId == materialId);
        return Ok(await query.OrderByDescending(m => m.Id).Take(500).ToListAsync(ct));
    }
}
