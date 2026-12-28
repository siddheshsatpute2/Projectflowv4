using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ProjectFlow.Infrastructure.Services;

namespace ProjectFlow.Api.Security;

/// <summary>
/// Enforces a "Module.Action" permission on the server. Never rely on the UI hiding a button.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute(string permission) : Attribute, IAsyncAuthorizationFilter
{
    public string Permission { get; } = permission;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedObjectResult(new { message = "Authentication required." });
            return;
        }

        var service = context.HttpContext.RequestServices.GetRequiredService<IPermissionService>();
        if (!await service.HasPermissionAsync(Permission, context.HttpContext.RequestAborted))
        {
            context.Result = new ObjectResult(new { message = $"Missing permission: {Permission}" }) { StatusCode = 403 };
        }
    }
}

/// <summary>Platform-level operations (tenant management) are restricted to the Super Admin role.</summary>
public sealed class SuperAdminOnlyAttribute : Attribute, IAsyncAuthorizationFilter
{
    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedObjectResult(new { message = "Authentication required." });
            return Task.CompletedTask;
        }
        if (!context.HttpContext.User.IsInRole("SuperAdmin"))
            context.Result = new ObjectResult(new { message = "Super Admin access is required." }) { StatusCode = 403 };
        return Task.CompletedTask;
    }
}
