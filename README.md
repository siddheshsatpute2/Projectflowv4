# ProjectFlow — Manufacturing ERP

Multi-tenant manufacturing ERP for industrial component, machinery part and ship spare part manufacturers.

**Stack:** React + TypeScript + Vite + MUI + Recharts · ASP.NET Core 10 Web API + EF Core 10 + ASP.NET Core Identity + JWT · Microsoft SQL Server.

The browser never talks to SQL Server. Every read and write goes through the API, which enforces authentication, permissions and tenant isolation server-side.

---

## What is implemented

| Area | Status |
|---|---|
| Authentication | ASP.NET Core Identity password hashing, JWT access tokens (20 min), refresh-token rotation with reuse detection, lockout, login history, logout revocation |
| Roles & permissions | 4 system roles (SuperAdmin, CompanyAdmin, BranchAdmin, Employee) + custom roles, 60+ module/action permissions, per-user allow/deny overrides, `[HasPermission]` enforced on every endpoint |
| Tenancy | `Company` = tenant, global EF query filters on every tenant-owned table, branch scoping for Branch Admin, Super Admin platform console |
| Super Admin | Company CRUD, activate/deactivate/suspend, create Company Admin, platform dashboard, audit log |
| Organisation | Branches, departments, users, roles |
| Customers | Full CRM record (contact, address, GSTIN, country, status), search + pagination, project and PO history, outstanding balance |
| Purchase orders | PO header, revisions with immutable snapshots, draft → pending → approved/rejected, locked once approved, generate project |
| Projects | Generated from an approved PO with the 15-stage plan; status machine; weighted progress recalculation |
| Manufacturing workflow | 15 configurable stages per tenant, per-stage department/assignee/dates/progress, stage dependencies with an explicit override, approval flags |
| Tasks | Project tasks, assignee, due date, progress, assignment notifications |
| Inventory | Material master, stock in/out/return/adjustment, balance after each movement, low-stock alerts and notifications |
| Billing & dispatch | Invoices with tax and payment recording; dispatches with transport and delivery status |
| Approvals & notifications | Approval request engine, in-app notifications, unread counts |
| Audit | `AuditLogs` with old/new JSON snapshots, username snapshot, IP, correlation id, source; written in the same transaction as the business change |
| Documents | Upload/download/delete with extension allow-list and 25 MB limit, versioning per file name, per tenant folder |
| Dashboards | Role-aware dashboard driven by live SQL queries (project status, stage status, monthly completion, billing, inventory usage) |
| Tests | xUnit integration tests: auth, 401/403, tenant isolation/IDOR, company suspension, PO → project workflow |

---

## Repository layout

```
backend/
  ProjectFlow.Api/            ASP.NET Core Web API (controllers, auth, security attributes, seeding)
  ProjectFlow.Infrastructure/ EF Core DbContext, entities, services (tenant context, audit writer, permissions)
  ProjectFlow.Tests/          xUnit integration tests (WebApplicationFactory + EF InMemory)
frontend/                     React + TypeScript + Vite app
database/                     SQL notes and the optional direct-change audit trigger
docs/                         Architecture, database, security, roadmap
```

---

## Prerequisites

- .NET 10 SDK
- Node.js 22+
- SQL Server (Developer/Express) or any reachable SQL Server instance, plus SSMS if you want to inspect data

---

## Quick start

### 1. Database

Create an empty database in SQL Server:

```sql
CREATE DATABASE ProjectFlowDb;
```

### 2. Backend configuration (secrets never go into the repository)

```bash
cd backend/ProjectFlow.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=ProjectFlowDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
dotnet user-secrets set "Jwt:SigningKey" "<64 random characters>"
dotnet user-secrets set "Bootstrap:SuperAdminEmail" "superadmin@yourcompany.com"
dotnet user-secrets set "Bootstrap:SuperAdminPassword" "<strong password>"
```

### 3. Schema

```bash
dotnet tool install --global dotnet-ef --version 10.0.0
dotnet ef migrations add InitialCreate --project ../ProjectFlow.Infrastructure --startup-project .
dotnet ef database update --project ../ProjectFlow.Infrastructure --startup-project .
```

If you skip this step and run the API with `ApplyMigrationsOnStartup=true`, the API creates the schema from the EF model (`EnsureCreated`) so you can start immediately. Generate the migration before you go to production.

### 4. Run the API

```bash
dotnet run          # http://localhost:5080 — Swagger at /swagger in Development
```

On first start the API seeds the permission catalogue, the four system roles and the bootstrap Super Admin from configuration.

### 5. Run the frontend

```bash
cd frontend
npm install
npm run dev         # http://localhost:5173
```

### Super Admin login

Super Admin accounts are defined in `backend/ProjectFlow.Api/superadmins.json`:

| Username | Password |
|---|---|
| `superadmin` | `ProjectFlow@2026` |

Edit that file on GitHub (add more entries, change a password, set `active`), restart the API — the accounts are created or updated. The sign-in box accepts the username or the email. The Admin Management page (`/super-admins`) shows the total count and the list. See `docs/PHASE1_SYSTEM_ADMIN.md`.

> The file is in the repository, so anyone who can read the repository can read those passwords. Keep the repo private, change the password before go-live and turn on MFA.

Sign in with a Super Admin account, create a company (this also creates its departments, its 15-stage workflow and its Company Admin), then sign in as that Company Admin.

---

## Configuration reference

| Setting | Purpose |
|---|---|
| `ConnectionStrings:DefaultConnection` | SQL Server connection string (secret) |
| `Jwt:Issuer`, `Jwt:Audience` | Token issuer/audience |
| `Jwt:SigningKey` | HS256 key, at least 32 bytes — **the API refuses to start without it** |
| `Jwt:AccessTokenMinutes` | Access token lifetime (default 20) |
| `Jwt:RefreshTokenDays` | Refresh token lifetime (default 7) |
| `Bootstrap:SuperAdminEmail` / `Bootstrap:SuperAdminPassword` | First-run Super Admin creation (only used when no such user exists) |
| `Cors:Origins` | Allowed frontend origins |
| `Storage:Root` | Document upload folder (defaults to `uploads` beside the binary) |
| `ApplyMigrationsOnStartup` | Apply EF migrations (or create the schema) at start-up |
| `SeedOnStartup` | Seed permissions and system roles at start-up |
| `VITE_API_BASE_URL` (frontend) | Base URL of the API |
| `VITE_BASE_PATH` (frontend) | Vite `base`, e.g. `/ProjectFlowv4/` for GitHub Pages |

Every setting can be supplied as an environment variable with `__` as the separator (`Jwt__SigningKey`).

---

## Roles and permissions

| Role | Scope |
|---|---|
| **SuperAdmin** | Platform: companies, subscriptions, platform dashboard, all audit logs. Separate login, no company |
| **CompanyAdmin** | Everything inside their company except company (tenant) management |
| **BranchAdmin** | Their branch: projects, stages, tasks, inventory, quality, dispatch; can approve workflow steps |
| **DepartmentAdmin** | Their department only: stages, tasks, quality, inventory of that department |
| **Employee** | Their assigned projects, tasks and documents; can update progress on their tasks |

Two-factor authentication (authenticator app) is available to every user from the **Security** page and is
prompted for Super Admin accounts. See `docs/ADMIN_STRUCTURE.md` for the full account hierarchy.

Permissions are `Module.Action` pairs (e.g. `Customers.Create`, `PurchaseOrders.Approve`). They are granted through roles or per-user overrides; an explicit deny always wins. The API checks them with `[HasPermission("...")]` — hiding a button in the UI is not a security control.

---

## API overview

| Area | Endpoints |
|---|---|
| Auth | `POST /api/auth/login`, `/refresh`, `/logout`, `GET /api/auth/me` |
| Platform | `GET/POST /api/companies`, `PUT /api/companies/{id}`, `POST /api/companies/{id}/activate\|deactivate\|suspend\|admin` |
| Organisation | `/api/branches`, `/api/departments`, `/api/users`, `/api/roles`, `/api/permissions` |
| Customers | `GET/POST /api/customers`, `GET/PUT/DELETE /api/customers/{id}` |
| Purchase orders | `/api/purchase-orders`, `/{id}/submit`, `/{id}/approve`, `/{id}/reject`, `/{id}/revisions`, `/{id}/generate-project` |
| Projects | `/api/projects`, `/{id}`, `/{id}/status`, `PUT /{projectId}/stages/{stageId}` |
| Tasks | `/api/tasks` |
| Inventory | `/api/materials`, `/{id}/movements`, `/api/stock-movements` |
| Billing | `/api/invoices`, `/{id}/payments`, `/api/invoices/summary` |
| Dispatch | `/api/dispatches` |
| Approvals / notifications | `/api/approvals`, `/api/notifications` |
| Audit | `/api/audit-logs` |
| Documents | `/api/documents` (upload, list, download, delete) |
| Dashboard | `GET /api/dashboard` |
| Health | `GET /health` |

---

## Tests

```bash
dotnet test backend/ProjectFlow.Tests/ProjectFlow.Tests.csproj
```

The integration tests boot the real API with `WebApplicationFactory`, swapping only the SQL Server provider for EF InMemory.

---

## Deployment

- **Frontend → GitHub Pages**: `.github/workflows/deploy-frontend.yml` builds with `VITE_BASE_PATH=/<repo-name>/` and `VITE_API_BASE_URL` from the repository variable `API_BASE_URL`, copies `index.html` to `404.html` for deep links, and deploys.
- **Backend**: run the API anywhere that can reach SQL Server (IIS, a Windows service, Docker). GitHub Pages cannot host the API or the database.
- **Docker**: `docker compose up --build` builds both images; provide `PROJECTFLOW_SQL_CONNECTION`, `PROJECTFLOW_JWT_SIGNING_KEY`, `PROJECTFLOW_SUPERADMIN_EMAIL`, `PROJECTFLOW_SUPERADMIN_PASSWORD` and `PROJECTFLOW_CORS_ORIGIN`.
- **Backup / restore**: use SQL Server's `BACKUP DATABASE ProjectFlowDb TO DISK = '...'` / `RESTORE DATABASE ...`; back up the `Storage:Root` folder for documents.

Do not expose SQL Server to the internet. Keep the connection string and signing key in a secret store.

See `docs/` for architecture, database, security, deployment, the production checklist, the client requirements checklist and `PHASE1_SYSTEM_ADMIN.md`.
