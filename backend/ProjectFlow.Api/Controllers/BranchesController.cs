using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/branches")]
public class BranchesController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    public record BranchInput(string Name, string Code, string? Address, string? City, string? State);

    [HttpGet]
    [HasPermission("Branches.View")]
    public async Task<IActionResult> List(CancellationToken ct)
        => Ok(await db.Branches.AsNoTracking().OrderBy(b => b.Name).ToListAsync(ct));

    [HttpPost]
    [HasPermission("Branches.Create")]
    public async Task<IActionResult> Create(BranchInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.Name) || string.IsNullOrWhiteSpace(input.Code))
            return BadRequest(new { message = "Branch name and code are required." });

        var code = input.Code.Trim().ToUpperInvariant();
        if (await db.Branches.AnyAsync(b => b.Code == code, ct))
            return Conflict(new { message = "A branch with this code already exists." });

        var branch = new Branch
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, Name = input.Name.Trim(), Code = code,
            Address = input.Address, City = input.City, State = input.State,
            IsActive = true, CreatedAtUtc = DateTime.UtcNow, CreatedBy = tenant.UserId.Value
        };
        db.Branches.Add(branch);
        await audit.WriteAsync("CREATE", "Branch", branch.Id.ToString(), null, branch, ct);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(List), new { id = branch.Id }, branch);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Branches.Edit")]
    public async Task<IActionResult> Update(Guid id, BranchInput input, CancellationToken ct)
    {
        var branch = await db.Branches.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (branch is null) return NotFound();

        var old = new { branch.Name, branch.Code, branch.Address, branch.City, branch.State, branch.IsActive };
        branch.Name = input.Name.Trim();
        branch.Code = input.Code.Trim().ToUpperInvariant();
        branch.Address = input.Address;
        branch.City = input.City;
        branch.State = input.State;

        await audit.WriteAsync("UPDATE", "Branch", id.ToString(), old, branch, ct);
        await db.SaveChangesAsync(ct);
        return Ok(branch);
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("Branches.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var branch = await db.Branches.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (branch is null) return NotFound();
        branch.IsDeleted = true;
        branch.IsActive = false;
        await audit.WriteAsync("DELETE", "Branch", id.ToString(), null, new { branch.Name, branch.Code }, ct);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/departments")]
public class DepartmentsController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit) : ControllerBase
{
    public record DepartmentInput(string Name, string Code, Guid? BranchId);

    [HttpGet]
    [HasPermission("Departments.View")]
    public async Task<IActionResult> List(CancellationToken ct)
        => Ok(await db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct));

    [HttpPost]
    [HasPermission("Departments.Create")]
    public async Task<IActionResult> Create(DepartmentInput input, CancellationToken ct)
    {
        if (tenant.TenantId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.Name) || string.IsNullOrWhiteSpace(input.Code))
            return BadRequest(new { message = "Department name and code are required." });

        var code = input.Code.Trim().ToUpperInvariant();
        if (await db.Departments.AnyAsync(d => d.Code == code, ct))
            return Conflict(new { message = "A department with this code already exists." });

        var department = new Department
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, BranchId = input.BranchId,
            Name = input.Name.Trim(), Code = code, IsActive = true, CreatedAtUtc = DateTime.UtcNow
        };
        db.Departments.Add(department);
        await audit.WriteAsync("CREATE", "Department", department.Id.ToString(), null, department, ct);
        await db.SaveChangesAsync(ct);
        return Ok(department);
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Departments.Edit")]
    public async Task<IActionResult> Update(Guid id, DepartmentInput input, CancellationToken ct)
    {
        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (department is null) return NotFound();

        var old = new { department.Name, department.Code, department.BranchId };
        department.Name = input.Name.Trim();
        department.Code = input.Code.Trim().ToUpperInvariant();
        department.BranchId = input.BranchId;

        await audit.WriteAsync("UPDATE", "Department", id.ToString(), old, department, ct);
        await db.SaveChangesAsync(ct);
        return Ok(department);
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("Departments.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (department is null) return NotFound();
        department.IsDeleted = true;
        department.IsActive = false;
        await audit.WriteAsync("DELETE", "Department", id.ToString(), null, new { department.Name }, ct);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
