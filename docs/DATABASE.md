# Database

SQL Server is the persistent store. The schema is defined by the EF Core model in
`backend/ProjectFlow.Infrastructure/ProjectFlowDbContext.cs`.

## Creating the schema

```bash
cd backend/ProjectFlow.Api
dotnet tool install --global dotnet-ef --version 10.0.0
dotnet ef migrations add InitialCreate --project ../ProjectFlow.Infrastructure --startup-project .
dotnet ef database update --project ../ProjectFlow.Infrastructure --startup-project .
```

If `ApplyMigrationsOnStartup=true` and no migration exists yet, the API calls `EnsureCreated()`
so the app still runs. Generate the migration before production.

`database/schema/001_baseline.sql` is the original hand-written baseline (Customers + AuditLogs only);
it is kept for reference and is superseded by the EF model.

## Tables

Platform: `Companies`, `Permissions`, `RolePermissions`, `LoginHistory`, `AuditLogs`
Identity: `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, … (ASP.NET Core Identity)
Tenant-owned (all have `TenantId` + a global query filter):
`Branches`, `Departments`, `UserPermissions`, `RefreshTokens`, `Customers`, `PurchaseOrders`,
`PurchaseOrderRevisions`, `Projects`, `WorkflowStages`, `StageDependencies`, `ProjectStages`,
`Tasks`, `Materials`, `StockMovements`, `Invoices`, `Dispatches`, `Notifications`,
`ApprovalRequests`, `Documents`, `QualityInspections`

## Indexes and constraints

- Unique: `Companies.Code`; `(TenantId, Code)` on Branches, Departments, Customers, Materials;
  `(TenantId, PoNumber)` on PurchaseOrders; `(TenantId, Code)` on Projects; `(TenantId, InvoiceNumber)`,
  `(TenantId, DispatchNumber)`, `(TenantId, InspectionNumber)`; `(PurchaseOrderId, RevisionNumber)`.
- `rowversion` on Customers, PurchaseOrders, Projects, ProjectStages, Materials.
- Lookup indexes on `(TenantId, TimestampUtc)` for audit logs, `(UserId, IsRead)` for notifications.

## Direct SQL changes

`database/audit/002_customer_direct_change_trigger.sql` is an optional AFTER INSERT/UPDATE/DELETE trigger
that writes row snapshots into `AuditLogs` with `ORIGINAL_LOGIN()` as the actor.

The application never sets `SESSION_CONTEXT('ProjectFlowSource')` today, so with the trigger enabled
application writes would also be recorded with `Source = 'DirectSQL'`. Set the session context in a
connection interceptor before enabling the trigger, and review retention and permissions first.
