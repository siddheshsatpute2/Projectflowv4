namespace ProjectFlow.Infrastructure.Services;

/// <summary>Permission catalogue and the default grants for the four system roles.</summary>
public static class PermissionCatalogue
{
    public sealed record ModuleDef(string Module, string[] Actions);

    public static readonly ModuleDef[] Modules =
    [
        new("Companies",   ["View", "Create", "Edit", "Delete", "Manage"]),
        new("Branches",    ["View", "Create", "Edit", "Delete"]),
        new("Departments", ["View", "Create", "Edit", "Delete"]),
        new("Users",       ["View", "Create", "Edit", "Delete", "Assign"]),
        new("Roles",       ["View", "Create", "Edit", "Delete", "Manage"]),
        new("Customers",   ["View", "Create", "Edit", "Delete", "Export"]),
        new("Vendors",     ["View", "Create", "Edit", "Delete", "Approve"]),
        new("Engineering", ["View", "Create", "Edit", "Approve", "Reject"]),
        new("Production",  ["View", "Create", "Edit", "Delete"]),
        new("Procurement", ["View", "Create", "Edit", "Approve", "Reject"]),
        new("Settings",    ["View", "Edit"]),
        new("PurchaseOrders", ["View", "Create", "Edit", "Delete", "Approve", "Reject", "Export"]),
        new("Projects",    ["View", "Create", "Edit", "Delete", "Approve", "Assign", "Export"]),
        new("Workflow",    ["View", "Create", "Edit", "Delete", "Approve", "Reject"]),
        new("Tasks",       ["View", "Create", "Edit", "Delete", "Assign"]),
        new("Inventory",   ["View", "Create", "Edit", "Delete", "Manage"]),
        new("Quality",     ["View", "Create", "Edit", "Approve", "Reject"]),
        new("Invoices",    ["View", "Create", "Edit", "Delete"]),
        new("Dispatches",  ["View", "Create", "Edit", "Delete", "Approve"]),
        new("Approvals",   ["View", "Approve", "Reject"]),
        new("Documents",   ["View", "Create", "Delete"]),
        new("Audit",       ["View", "Export"]),
        new("Reports",     ["View", "Export"])
    ];

    public static IEnumerable<(string Module, string Action)> All()
        => Modules.SelectMany(m => m.Actions.Select(a => (m.Module, a)));

    public static readonly string[] SystemRoles = ["SuperAdmin", "CompanyAdmin", "BranchAdmin", "DepartmentAdmin", "Employee"];

    /// <summary>Permission names granted to a system role. SuperAdmin is granted everything at runtime.</summary>
    public static IReadOnlyCollection<string> DefaultsFor(string role)
    {
        var all = All().Select(p => $"{p.Module}.{p.Action}").ToArray();
        return role switch
        {
            "SuperAdmin" => all,
            "CompanyAdmin" => all.Where(p => !p.StartsWith("Companies.")).ToArray(),
            "BranchAdmin" => all.Where(p => AllowedForBranchAdmin.Contains(p)).ToArray(),
            "DepartmentAdmin" => all.Where(p => AllowedForDepartmentAdmin.Contains(p)).ToArray(),
            "Employee" => all.Where(p => AllowedForEmployee.Contains(p)).ToArray(),
            _ => []
        };
    }

    private static readonly HashSet<string> AllowedForBranchAdmin =
    [
        "Branches.View", "Departments.View", "Users.View", "Users.Assign",
        "Customers.View", "Customers.Create", "Customers.Edit",
        "Vendors.View", "Vendors.Create", "Vendors.Edit",
        "Engineering.View", "Engineering.Create", "Engineering.Edit",
        "Production.View", "Production.Create", "Production.Edit",
        "Procurement.View", "Procurement.Create", "Procurement.Edit",
        "Settings.View",
        "PurchaseOrders.View", "PurchaseOrders.Create", "PurchaseOrders.Edit",
        "Projects.View", "Projects.Create", "Projects.Edit", "Projects.Assign",
        "Workflow.View", "Workflow.Edit", "Workflow.Approve", "Workflow.Reject",
        "Tasks.View", "Tasks.Create", "Tasks.Edit", "Tasks.Assign",
        "Inventory.View", "Inventory.Create", "Inventory.Edit", "Inventory.Manage",
        "Quality.View", "Quality.Create", "Quality.Edit",
        "Invoices.View", "Dispatches.View", "Dispatches.Create", "Dispatches.Edit",
        "Approvals.View", "Approvals.Approve", "Approvals.Reject",
        "Documents.View", "Documents.Create", "Documents.Delete",
        "Reports.View", "Audit.View"
    ];

    /// <summary>
    /// Department Admin: full control of their own department's stages and tasks, and read access
    /// to the rest. Data is further limited to the user's DepartmentId by the API (see ITenantContext.IsDepartmentScoped).
    /// </summary>
    private static readonly HashSet<string> AllowedForDepartmentAdmin =
    [
        "Departments.View", "Users.View", "Customers.View", "Vendors.View",
        "Engineering.View", "Engineering.Create", "Engineering.Edit", "Engineering.Approve", "Engineering.Reject",
        "Production.View", "Production.Create", "Production.Edit",
        "Procurement.View", "Procurement.Create", "Procurement.Edit",
        "Settings.View",
        "PurchaseOrders.View", "Projects.View", "Projects.Edit",
        "Workflow.View", "Workflow.Edit", "Workflow.Approve", "Workflow.Reject",
        "Tasks.View", "Tasks.Create", "Tasks.Edit", "Tasks.Assign",
        "Inventory.View", "Inventory.Create", "Inventory.Edit", "Inventory.Manage",
        "Quality.View", "Quality.Create", "Quality.Edit", "Quality.Approve", "Quality.Reject",
        "Invoices.View", "Dispatches.View",
        "Approvals.View", "Approvals.Approve", "Approvals.Reject",
        "Documents.View", "Documents.Create", "Reports.View"
    ];

    private static readonly HashSet<string> AllowedForEmployee =
    [
        "Customers.View", "Vendors.View", "Engineering.View", "Production.View", "Procurement.View", "Projects.View", "Workflow.View", "Tasks.View", "Tasks.Edit",
        "Inventory.View", "Quality.View", "Quality.Create", "Documents.View", "Documents.Create"
    ];
}
