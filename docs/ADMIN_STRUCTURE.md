# Admin structure

The account hierarchy agreed for the platform, and how each level maps to the application.

## Accounts

| Account type | Quantity | Role in the app | Scope |
|---|---|---|---|
| Super Admin (platform owner) | 1 | `SuperAdmin` | Whole platform: companies, subscriptions, platform dashboard, all audit logs |
| Backup Super Admin | 1 (optional) | `SuperAdmin` | Same as above — a separate account so the platform never depends on one person |
| Company Admin | 2–3 per company | `CompanyAdmin` | Their own company only: users, roles, branches, departments, projects, POs, reports, company audit log |
| Department Admin | 3–5 per company | `DepartmentAdmin` | Their own department only: stage progress, tasks, quality, inventory of that department |
| Employee | as required | `Employee` | Assigned projects and tasks; can update progress on their own tasks |

## What the code does for each level

| Rule | Where it is enforced |
|---|---|
| Super Admin has its own separate login | Users with the `SuperAdmin` role have `TenantId = null`; they are created only from **Companies → Super Admins** (`/api/super-admins`) |
| A Company Admin never sees another company's data | EF global query filter `TenantId == tenant_id` claim on every tenant-owned table |
| A Department Admin only accesses their department | `ITenantContext.IsDepartmentScoped` — projects, tasks, users and materials are filtered to `DepartmentId`; stage updates are rejected for another department |
| Every login, create, update and delete is recorded | `AuditLogs` (old/new JSON, user, IP, correlation id) + `LoginHistory` for every sign-in attempt |
| Role-based access control | Roles → permissions (`RolePermissions`), per-user overrides (`UserPermissions`), `[HasPermission("Module.Action")]` on every endpoint |
| MFA for Super Admin accounts | TOTP (authenticator app) — **Security** page; a Super Admin without MFA sees a warning banner after sign-in |
| Never share admin credentials | One account per person; the `SuperAdmins` screen lists who has the role and lets you deactivate an account |

## Setting up a new company

1. Sign in as Super Admin.
2. **Companies → New company** — creates the company, its 7 default departments, the 15-stage workflow and the first Company Admin.
3. Sign in as that Company Admin → **Branches**, **Departments**, **Users**.
4. Create each Department Admin with role `DepartmentAdmin` **and a department** (the API rejects it without one).
5. Create employees with role `Employee`.

## Creating the backup Super Admin

1. Sign in as Super Admin → open **Companies** page → **Super Admins** section (`GET/POST /api/super-admins`).
2. Give the second person their own email and password.
3. Both accounts should turn on MFA (Security page).

## Department Admins — default permissions

`DepartmentAdmin` gets: department view, customer view, project view/edit, workflow view/edit/approve/reject,
task view/create/edit/assign, inventory view/create/edit/manage, quality view/create/edit/approve/reject,
invoice and dispatch view, approvals, documents, reports.

Permissions can be fine-tuned per user from **Users → permissions** (permission overrides) without changing the role.
