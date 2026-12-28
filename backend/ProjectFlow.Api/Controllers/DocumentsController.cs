using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/documents")]
public class DocumentsController(ProjectFlowDbContext db, ITenantContext tenant, IAuditWriter audit, IConfiguration config) : ControllerBase
{
    private const long MaxFileSizeBytes = 25 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions =
        [".pdf", ".dwg", ".dxf", ".step", ".stp", ".igs", ".png", ".jpg", ".jpeg", ".docx", ".xlsx", ".csv", ".txt", ".zip"];

    private string StorageRoot => config["Storage:Root"] is { Length: > 0 } root
        ? root
        : Path.Combine(AppContext.BaseDirectory, "uploads");

    [HttpGet]
    [HasPermission("Documents.View")]
    public async Task<IActionResult> List([FromQuery] string? entityType, [FromQuery] Guid? entityId,
        [FromQuery] Guid? projectId, CancellationToken ct)
    {
        var query = db.Documents.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(d => d.EntityType == entityType);
        if (entityId is not null) query = query.Where(d => d.EntityId == entityId);
        if (projectId is not null) query = query.Where(d => d.ProjectId == projectId);
        return Ok(await query.OrderByDescending(d => d.UploadedAtUtc).Take(200).ToListAsync(ct));
    }

    [HttpPost]
    [HasPermission("Documents.Create")]
    [RequestSizeLimit(MaxFileSizeBytes + 1024 * 1024)]
    public async Task<IActionResult> Upload([FromForm] IFormFile? file, [FromForm] string? entityType,
        [FromForm] Guid? entityId, [FromForm] Guid? projectId, CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null) return Unauthorized();
        if (file is null || file.Length == 0) return BadRequest(new { message = "A file is required." });
        if (file.Length > MaxFileSizeBytes) return BadRequest(new { message = "File exceeds the 25 MB limit." });

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            return BadRequest(new { message = $"File type '{extension}' is not allowed." });

        var tenantFolder = Path.Combine(StorageRoot, tenant.TenantId.Value.ToString("N"));
        Directory.CreateDirectory(tenantFolder);

        var storedName = $"{Guid.NewGuid():N}{extension}";
        var storedPath = Path.Combine(tenantFolder, storedName);

        await using (var stream = System.IO.File.Create(storedPath))
        {
            await file.CopyToAsync(stream, ct);
        }

        var previousVersions = await db.Documents
            .Where(d => d.EntityType == (entityType ?? "General") && d.EntityId == entityId && d.FileName == file.FileName)
            .CountAsync(ct);

        var document = new Document
        {
            Id = Guid.NewGuid(), TenantId = tenant.TenantId.Value, ProjectId = projectId,
            EntityType = string.IsNullOrWhiteSpace(entityType) ? "General" : entityType!,
            EntityId = entityId, FileName = Path.GetFileName(file.FileName),
            StoredPath = storedPath, ContentType = file.ContentType ?? "application/octet-stream",
            SizeBytes = file.Length, Version = previousVersions + 1,
            UploadedBy = tenant.UserId.Value, UploadedAtUtc = DateTime.UtcNow
        };

        db.Documents.Add(document);
        await audit.WriteAsync("CREATE", "Document", document.Id.ToString(), null, new { document.FileName, document.EntityType, document.Version }, ct);
        await db.SaveChangesAsync(ct);

        return Ok(new { document.Id, document.FileName, document.Version, document.SizeBytes, document.UploadedAtUtc });
    }

    [HttpGet("{id:guid}/download")]
    [HasPermission("Documents.View")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var document = await db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id, ct);
        if (document is null) return NotFound();
        if (!System.IO.File.Exists(document.StoredPath)) return NotFound(new { message = "File is missing from storage." });

        var stream = System.IO.File.OpenRead(document.StoredPath);
        return File(stream, document.ContentType, document.FileName);
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("Documents.Delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var document = await db.Documents.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (document is null) return NotFound();

        db.Documents.Remove(document);
        await audit.WriteAsync("DELETE", "Document", id.ToString(), null, new { document.FileName }, ct);
        await db.SaveChangesAsync(ct);

        try { if (System.IO.File.Exists(document.StoredPath)) System.IO.File.Delete(document.StoredPath); }
        catch (IOException) { /* file cleanup is best-effort; the record is already gone */ }

        return NoContent();
    }
}
