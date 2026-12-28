using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProjectFlow.Infrastructure;

namespace ProjectFlow.Tests;

/// <summary>
/// Boots the real API in-memory: real controllers, real Identity, real authorization and
/// query filters — only the SQL Server provider is swapped for the EF InMemory provider.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"projectflow-tests-{Guid.NewGuid():N}";

    public const string SuperAdminEmail = "superadmin@test.local";
    public const string SuperAdminPassword = "SuperAdmin#123";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Jwt:SigningKey", "test-signing-key-that-is-definitely-long-enough-1234567890");
        builder.UseSetting("Jwt:Issuer", "ProjectFlow");
        builder.UseSetting("Jwt:Audience", "ProjectFlow.Client");
        builder.UseSetting("Jwt:AccessTokenMinutes", "20");
        builder.UseSetting("Bootstrap:SuperAdminEmail", SuperAdminEmail);
        builder.UseSetting("Bootstrap:SuperAdminPassword", SuperAdminPassword);
        builder.UseSetting("SeedOnStartup", "true");
        builder.UseSetting("ApplyMigrationsOnStartup", "false");

        builder.ConfigureServices(services =>
        {
            var removable = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<ProjectFlowDbContext>)
                            || d.ServiceType == typeof(ProjectFlowDbContext)
                            || (d.ServiceType.IsGenericType
                                && d.ServiceType.GetGenericTypeDefinition().Name == "IDbContextOptionsConfiguration`1"))
                .ToList();

            foreach (var descriptor in removable) services.Remove(descriptor);

            // The in-memory provider has no transactions — the controllers use real transactions for
// SQL Server, so the InMemory "transaction ignored" warning must be ignored in tests.
            services.AddDbContext<ProjectFlowDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName)
                       .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        });
    }
}
