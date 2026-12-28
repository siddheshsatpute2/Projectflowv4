# Architecture

## Layers

- `ProjectFlow.Api` — controllers, JWT auth, permission attribute, seeding, error handling.
- `ProjectFlow.Infrastructure` — EF Core `ProjectFlowDbContext`, entities, `ITenantContext`, `IAuditWriter`, `IPermissionService`.
- `frontend` — React SPA; holds no business state, only cache (TanStack Query).

## Request pipeline

1. CORS → rate limiter → authentication (JWT bearer, no inbound claim mapping) → authorization.
2. `ITenantContext` reads `sub`, `tenant_id`, `branch_id`, `role` claims from the validated principal.
3. `ProjectFlowDbContext` is scoped per request and receives `ITenantContext`; every tenant-owned entity has
   `HasQueryFilter(x => x.TenantId == _tenantId)` where `_tenantId` comes from the validated claim — never from the request body.
4. `[HasPermission("Module.Action")]` runs as an authorization filter and asks `IPermissionService`, which resolves
   the user's roles → `RolePermissions`, then applies `UserPermissions` overrides (deny wins).
5. Writes add an `AuditLogs` row to the same DbContext and save it inside the same transaction.

## Multi-tenancy

- `Company.Id` is the `TenantId` used everywhere.
- Super Admin has no `tenant_id` claim; tenant-scoped queries return nothing for them, and the platform
  console uses explicit `IgnoreQueryFilters()` queries (see `DashboardController.PlatformAsync`, `CompaniesController`).
- `ApplicationUser` has **no** query filter because login must find a user before any tenant claim exists;
  `UsersController` filters by `tenant.TenantId` explicitly.
- Branch Admin: `ProjectsController.List` and `UsersController.List` further restrict to `tenant.BranchId`.

## Decisions

1. SQL Server is the source of truth; the browser never connects to it.
2. Tenant identity comes only from a validated server-side claim.
3. Business write and audit insert share a database transaction.
4. Soft deletion is the default for business records (`IsDeleted`).
5. `rowversion` columns support optimistic concurrency.
6. Document uploads are validated by extension allow-list and size, stored per tenant folder.
7. Refresh tokens are stored as SHA-256 hashes and rotated on every use; reuse revokes the whole token family.

## Not yet implemented

- SignalR real-time notifications (polling + unread count is used instead).
- Transactional outbox for notifications.
- Direct-SQL reconciliation worker (Change Tracking / CDC) — the optional trigger in `database/audit` is the starting point.
- MFA, password reset flow, email delivery.
