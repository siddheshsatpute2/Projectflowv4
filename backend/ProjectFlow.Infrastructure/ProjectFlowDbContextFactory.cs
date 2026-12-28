using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ProjectFlow.Infrastructure;

/// <summary>
/// Used only by `dotnet ef migrations add` / `dotnet ef database update`.
/// The design-time factory never connects to a database for `migrations add`.
/// </summary>
public class ProjectFlowDbContextFactory : IDesignTimeDbContextFactory<ProjectFlowDbContext>
{
    public ProjectFlowDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Server=localhost;Database=ProjectFlowDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

        var options = new DbContextOptionsBuilder<ProjectFlowDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new ProjectFlowDbContext(options);
    }
}
