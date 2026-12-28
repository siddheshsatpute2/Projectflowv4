# Production readiness checklist

Status: ✅ done · ⚠️ partly done / needs a step on your side · ❌ not done

## 0. Gates that must pass before the first client goes live

| # | Gate | Status |
|---|---|---|
| G1 | `dotnet build` succeeds on your machine or in CI | ❌ never run — NuGet was unreachable when this was written |
| G2 | `dotnet test` (auth, permissions, tenant isolation, PO → project) passes | ❌ written, never executed |
| G3 | `dotnet ef migrations add InitialCreate` generated and applied to SQL Server | ❌ not generated yet |
| G4 | A real login works end to end against the deployed API | ❌ not yet exercised |

Nothing below matters until G1–G4 are green. Run them first and send me the errors.

## 1. Security

| Item | Status |
|---|---|
| Password hashing (ASP.NET Core Identity), lockout after 5 attempts | ✅ |
| JWT access tokens, short lifetime, issuer/audience/signature validation | ✅ |
| Refresh-token rotation, revocation, reuse detection | ✅ |
| Permission checks enforced on the API, not just hidden in the UI | ✅ |
| Tenant isolation with EF global query filters; branch scoping | ✅ |
| Parameterised queries (EF Core LINQ) | ✅ |
| Rate limiting: 30 sign-ins/min per policy, 600 requests/min per IP globally | ✅ |
| Security headers (nosniff, frame deny, referrer policy, permissions policy) | ✅ |
| HSTS + HTTPS redirect outside Development (`Https:Redirect`) | ✅ |
| CORS from configuration, not hard-coded | ✅ |
| Upload validation: extension allow-list, 25 MB cap, per-tenant folder | ✅ |
| Uniform error responses, no stack traces to the client | ✅ |
| Secrets from user-secrets / environment variables; fail-fast on a missing signing key | ✅ |
| Audit trail append-only for the application login | ⚠️ SQL script written (`database/security/003_audit_immutability.sql`) — must be run by a DBA |
| Dedicated least-privilege SQL login (not db_owner) | ⚠️ documented in `docs/DEPLOYMENT.md` |
| MFA for privileged roles (TOTP authenticator app; prompt for Super Admin) | ✅ code + Security page — needs a real device to test |
| Department Admin scoping (projects, tasks, users, materials) | ✅ |
| Password reset / email delivery | ❌ |
| SQL Server Audit or Change Tracking for direct database edits | ❌ |
| Penetration test / independent review | ❌ |

## 2. Data and operations

| Item | Status |
|---|---|
| EF migrations as the schema source of truth | ⚠️ model ready, migration to be generated (G3) |
| `rowversion` optimistic concurrency on key tables | ✅ |
| Soft delete for business records | ✅ |
| Audit log with old/new values, user, IP, correlation id | ✅ |
| Backup / restore scripts | ✅ `database/ops/004_backup_restore.sql` |
| Document storage backup | ⚠️ noted — copy `Storage:Root` on the same schedule |
| Health endpoints `/health`, `/health/ready` | ✅ |
| Structured logs | ⚠️ default ASP.NET logging; no central sink yet |
| Monitoring / alerting | ❌ |

## 3. Deployment

| Item | Status |
|---|---|
| Deployment guide (database, API, frontend, first run, troubleshooting) | ✅ `docs/DEPLOYMENT.md` |
| Production config template | ✅ `appsettings.Production.example.json` |
| Docker images: non-root user, layer-cached restore, nginx SPA fallback, `.dockerignore` | ✅ |
| CI: backend build + tests + frontend build | ✅ `.github/workflows/ci.yml` |
| Frontend deploy to GitHub Pages with the API URL from a repo variable | ✅ |
| API hosting (Windows service / IIS / Docker) | ⚠️ documented — you must choose and host it |
| TLS certificate + domain | ❌ your infrastructure |

## 4. Features from the client notes still to build

| Item | Status |
|---|---|
| Planning: plan assigned to, weightage / time required, critical %, then locked | ❌ |
| QA check + approval screen | ❌ (table exists) |
| Task screens: my tasks, who assigned what, pending tasks report | ❌ (API exists) |
| Per-page % summary + pie chart | ⚠️ dashboard has charts; module pages do not |
| Workflow designer (add / reorder stages) | ❌ |
| Quality inspection API | ❌ |
| Real-time notifications (SignalR) | ❌ (polling today) |
| Documents screen (upload / download) | ❌ (API exists) |

## 5. Suggested order

1. Run G1–G4 on your machine and fix what the compiler reports.
2. Generate the migration and apply it (G3).
3. Host the API (IIS / Docker) and point `API_BASE_URL` at it.
4. Run the audit-immutability script and create the least-privilege SQL login.
5. Set the real `Cors:Origins`, remove the bootstrap credentials, change the Super Admin password.
6. Then continue the client features (planning → QA → task screens → per-page summaries).
