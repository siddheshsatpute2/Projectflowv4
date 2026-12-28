using ProjectFlow.Infrastructure.Models;

namespace ProjectFlow.Api.Infrastructure;

/// <summary>Creates the default departments and the 15-stage workflow for a new company (tenant).</summary>
public static class TenantProvisioner
{
    public static (List<Department> Departments, List<WorkflowStage> Stages, List<StageDependency> Dependencies)
        BuildDefaults(Guid tenantId)
    {
        var departments = DbSeeder.DefaultDepartments
            .Select(name => new Department
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = name,
                Code = name.Length > 4 ? name[..4].ToUpperInvariant() : name.ToUpperInvariant(),
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            })
            .ToList();

        var departmentByName = departments.ToDictionary(d => d.Name, d => d.Id);

        var stages = new List<WorkflowStage>();
        var dependencies = new List<StageDependency>();
        WorkflowStage? previous = null;

        for (var i = 0; i < DbSeeder.DefaultStages.Length; i++)
        {
            var (name, department, requiresApproval, weight) = DbSeeder.DefaultStages[i];
            var stage = new WorkflowStage
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = name,
                Sequence = i + 1,
                DepartmentId = departmentByName.TryGetValue(department, out var departmentId) ? departmentId : null,
                RequiresApproval = requiresApproval,
                Weight = weight,
                IsActive = true
            };
            stages.Add(stage);

            if (previous is not null)
            {
                dependencies.Add(new StageDependency
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageId = stage.Id,
                    DependsOnStageId = previous.Id
                });
            }
            previous = stage;
        }

        return (departments, stages, dependencies);
    }
}
