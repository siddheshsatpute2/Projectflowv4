using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectFlow.Api.Infrastructure;
using ProjectFlow.Api.Services;
using ProjectFlow.Api.Security;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Controllers;

[ApiController]
[Route("api/companies")]
[SuperAdminOnly]
public class CompaniesController(
    ProjectFlowDbContext db,
    UserManager<ApplicationUser> userManager,
    IAuditWriter audit,
    ITenantContext tenant,
    TokenService tokenService) : ControllerBase
{
    public record CompanyInput(string Name, string Code, string? ContactEmail, string? ContactPhone,
        string? Country, string? Gstin, string? SubscriptionPlan, string? AdminEmail, string? AdminPassword, string? AdminFullName,
        int? SeatLimit = null, DateTime? SubscriptionExpiresAtUtc = null, string? EnabledModules = null);

    public record SuspendInput(string? Reason);
    public record CompanyAdminInput(string Email, string Password, string? FullName);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search, CancellationToken ct)
    {
        var query = db.Companies.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(c => c.Name.Contains(search) || c.Code.Contains(search));

        var companies = await query.OrderBy(c => c.Name).ToListAsync(ct);

        var userCounts = await db.Users.AsNoTracking()
            .Where(u => u.TenantId != null && !u.IsDeleted)
            .GroupBy(u => u.TenantId!.Value)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var projectCounts = await db.Projects.IgnoreQueryFilters().AsNoTracking()
            .Where(p => !p.IsDeleted)
            .GroupBy(p => p.TenantId)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var adminRoleId = await db.Roles.Where(r => r.Name == "CompanyAdmin").Select(r => r.Id).FirstOrDefaultAsync(ct);
        var admins = await (from ur in db.UserRoles
                            join u in db.Users on ur.UserId equals u.Id
                            where ur.RoleId == adminRoleId && u.TenantId != null && !u.IsDeleted
                            select new { TenantId = u.TenantId!.Value, u.Id }).ToListAsync(ct);

        return Ok(companies.Select(c => new
        {
            c.Id, c.Name, c.Code, c.ContactEmail, c.ContactPhone, c.Country, c.Gstin, c.SubscriptionPlan,
            c.IsActive, c.IsSuspended, c.SuspendedAtUtc, c.SuspensionReason, c.CreatedAtUtc,
            c.SeatLimit, c.SubscriptionExpiresAtUtc, c.EnabledModules,
            userCount = userCounts.FirstOrDefault(x => x.TenantId == c.Id)?.Count ?? 0,
            projectCount = projectCounts.FirstOrDefault(x => x.TenantId == c.Id)?.Count ?? 0,
            adminUserId = admins.FirstOrDefault(a => a.TenantId == c.Id)?.Id
        }));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var company = await db.Companies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        if (company is null) return NotFound();
        return Ok(company);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CompanyInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || string.IsNullOrWhiteSpace(input.Code))
            return BadRequest(new { message = "Company name and code are required." });

        var code = input.Code.Trim().ToUpperInvariant();
        if (await db.Companies.AnyAsync(c => c.Code == code, ct))
            return Conflict(new { message = "A company with this code already exists." });

        if (string.IsNullOrWhiteSpace(input.AdminEmail) || string.IsNullOrWhiteSpace(input.AdminPassword))
            return BadRequest(new { message = "An initial Company Admin email and password are required." });

        var company = new Company
        {
            Id = Guid.NewGuid(),
            Name = input.Name.Trim(),
            Code = code,
            ContactEmail = input.ContactEmail,
            ContactPhone = input.ContactPhone,
            Country = input.Country,
            Gstin = input.Gstin,
            SubscriptionPlan = string.IsNullOrWhiteSpace(input.SubscriptionPlan) ? "Standard" : input.SubscriptionPlan,
            SeatLimit = input.SeatLimit,
            SubscriptionExpiresAtUtc = input.SubscriptionExpiresAtUtc,
            EnabledModules = input.EnabledModules,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        db.Companies.Add(company);
        var (departments, stages, dependencies) = TenantProvisioner.BuildDefaults(company.Id);
        db.Departments.AddRange(departments);
        db.WorkflowStages.AddRange(stages);
        db.StageDependencies.AddRange(dependencies);
        await db.SaveChangesAsync(ct);

        var admin = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = input.AdminEmail.Trim(),
            Email = input.AdminEmail.Trim(),
            EmailConfirmed = true,
            FullName = string.IsNullOrWhiteSpace(input.AdminFullName) ? "Company Admin" : input.AdminFullName!.Trim(),
            TenantId = company.Id,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(admin, input.AdminPassword!);
        if (!result.Succeeded)
        {
            await tx.RollbackAsync(ct);
            return BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });
        }
        await userManager.AddToRoleAsync(admin, "CompanyAdmin");

        await audit.WriteAsync("CREATE", "Company", company.Id.ToString(), null,
            new { company.Name, company.Code, AdminEmail = admin.Email }, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = company.Id }, new { company, adminEmail = admin.Email });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, CompanyInput input, CancellationToken ct)
    {
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (company is null) return NotFound();

        var old = new { company.Name, company.ContactEmail, company.ContactPhone, company.Country, company.Gstin, company.SubscriptionPlan };
        company.Name = string.IsNullOrWhiteSpace(input.Name) ? company.Name : input.Name.Trim();
        company.ContactEmail = input.ContactEmail;
        company.ContactPhone = input.ContactPhone;
        company.Country = input.Country;
        company.Gstin = input.Gstin;
        if (!string.IsNullOrWhiteSpace(input.SubscriptionPlan)) company.SubscriptionPlan = input.SubscriptionPlan!;
        company.SeatLimit = input.SeatLimit;
        company.SubscriptionExpiresAtUtc = input.SubscriptionExpiresAtUtc;
        company.EnabledModules = input.EnabledModules;

        await audit.WriteAsync("UPDATE", "Company", id.ToString(), old, new { company.Name, company.ContactEmail, company.ContactPhone, company.Country, company.Gstin, company.SubscriptionPlan }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(company);
    }

    [HttpPost("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken ct)
    {
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (company is null) return NotFound();
        company.IsActive = true;
        company.IsSuspended = false;
        company.SuspensionReason = null;
        company.SuspendedAtUtc = null;
        await audit.WriteAsync("UPDATE", "Company", id.ToString(), null, new { company.IsActive, company.IsSuspended }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { company.Id, company.IsActive, company.IsSuspended });
    }

    [HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (company is null) return NotFound();
        company.IsActive = false;
        await audit.WriteAsync("UPDATE", "Company", id.ToString(), null, new { company.IsActive }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { company.Id, company.IsActive });
    }

    [HttpPost("{id:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid id, SuspendInput input, CancellationToken ct)
    {
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (company is null) return NotFound();
        company.IsSuspended = true;
        company.SuspendedAtUtc = DateTime.UtcNow;
        company.SuspensionReason = input.Reason;
        await audit.WriteAsync("UPDATE", "Company", id.ToString(), null, new { company.IsSuspended, company.SuspensionReason }, ct);
        await db.SaveChangesAsync(ct);
        return Ok(new { company.Id, company.IsSuspended, company.SuspensionReason });
    }

    [HttpPost("{id:guid}/admin")]
    public async Task<IActionResult> CreateCompanyAdmin(Guid id, CompanyAdminInput input, CancellationToken ct)
    {
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (company is null) return NotFound();
        if (string.IsNullOrWhiteSpace(input.Email) || string.IsNullOrWhiteSpace(input.Password))
            return BadRequest(new { message = "Email and password are required." });

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = input.Email.Trim(),
            Email = input.Email.Trim(),
            EmailConfirmed = true,
            FullName = string.IsNullOrWhiteSpace(input.FullName) ? "Company Admin" : input.FullName!.Trim(),
            TenantId = company.Id,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, input.Password);
        if (!result.Succeeded) return BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });

        await userManager.AddToRoleAsync(user, "CompanyAdmin");
        await audit.WriteAsync("CREATE", "User", user.Id.ToString(), null, new { user.Email, Role = "CompanyAdmin" }, ct);
        await db.SaveChangesAsync(ct);

        return Ok(new { user.Id, user.Email, user.FullName, role = "CompanyAdmin" });
    }

    /// <summary>Kills every active session of the company (revokes all refresh tokens).</summary>
    [HttpPost("{id:guid}/force-logout")]
    public async Task<IActionResult> ForceLogout(Guid id, CancellationToken ct)
    {
        var tokens = await db.RefreshTokens.IgnoreQueryFilters()
            .Where(t => t.TenantId == id && t.RevokedAtUtc == null).ToListAsync(ct);
        foreach (var token in tokens)
        {
            token.RevokedAtUtc = DateTime.UtcNow;
            token.RevokedReason = "Force sign-out by platform administrator";
        }
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("UPDATE", "Company", id.ToString(), null, new { forceLogout = true, revokedSessions = tokens.Count }, ct);
        return Ok(new { revoked = tokens.Count });
    }

    /// <summary>Super Admin signs in as the company's Company Admin for support — recorded in the audit log.</summary>
    [HttpPost("{id:guid}/impersonate")]
    public async Task<IActionResult> Impersonate(Guid id, CancellationToken ct)
    {
        var adminRoleId = await db.Roles.Where(r => r.Name == "CompanyAdmin").Select(r => r.Id).FirstOrDefaultAsync(ct);
        var userId = await (from ur in db.UserRoles
                            join u in db.Users on ur.UserId equals u.Id
                            where ur.RoleId == adminRoleId && u.TenantId == id && u.IsActive && !u.IsDeleted
                            select (Guid?)u.Id).FirstOrDefaultAsync(ct);
        if (userId is null) return NotFound(new { message = "This company has no active Company Admin." });

        var user = await userManager.FindByIdAsync(userId.Value.ToString());
        if (user is null) return NotFound();

        var roles = await userManager.GetRolesAsync(user);
        var accessToken = tokenService.CreateAccessToken(user, roles);
        var refresh = TokenService.NewRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(), UserId = user.Id, TenantId = user.TenantId,
            TokenHash = TokenService.Hash(refresh),
            CreatedAtUtc = DateTime.UtcNow, ExpiresAtUtc = DateTime.UtcNow.AddHours(8),
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent = Request.Headers.UserAgent.ToString()
        });
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync("IMPERSONATE", "User", user.Id.ToString(), null,
            new { companyId = id, targetEmail = user.Email, by = tenant.UserId }, ct);

        return Ok(new
        {
            accessToken,
            expiresAtUtc = DateTime.UtcNow.AddMinutes(tokenService.AccessTokenMinutes),
            refreshToken = refresh,
            user = new { user.Id, user.Email, user.FullName, user.TenantId }
        });
    }
}
