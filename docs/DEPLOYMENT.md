# Deployment guide

Three pieces, three places: SQL Server, the ASP.NET Core API, and the static React frontend.
GitHub Pages can host only the frontend — the API and the database need a real host.

```
browser ──https──► frontend (Pages or nginx)
                        │  fetch  VITE_API_BASE_URL
                        ▼
                 API (Kestrel + ASP.NET Core)  ──► SQL Server (private network)
```

---

## 1. Database (SQL Server)

```sql
CREATE DATABASE ProjectFlowDb;
GO
CREATE LOGIN ProjectFlowApp WITH PASSWORD = 'use-a-long-random-password';
GO
USE ProjectFlowDb;
CREATE USER ProjectFlowApp FOR LOGIN ProjectFlowApp;
ALTER ROLE db_datareader ADD MEMBER ProjectFlowApp;
ALTER ROLE db_datawriter ADD MEMBER ProjectFlowApp;
ALTER ROLE db_ddladmin ADD MEMBER ProjectFlowApp;   -- only while migrations run; remove afterwards
```

Apply the schema from a machine that has the .NET SDK:

```bash
cd backend/ProjectFlow.Api
dotnet tool install --global dotnet-ef --version 10.0.0
dotnet ef migrations add InitialCreate --project ../ProjectFlow.Infrastructure --startup-project .
dotnet ef database update --project ../ProjectFlow.Infrastructure --startup-project .
```

Then lock the audit trail (run as a DBA, edit the login name):

```sql
-- database/security/003_audit_immutability.sql
```

Backups: `database/ops/004_backup_restore.sql` — schedule the full backup daily and copy the
document folder (`Storage:Root`) on the same schedule.

---

## 2. API (ASP.NET Core)

### Publish

```bash
dotnet publish backend/ProjectFlow.Api/ProjectFlow.Api.csproj -c Release -o C:\ProjectFlow\api
```

### Configure (environment variables — never in appsettings.json)

| Variable | Value |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__DefaultConnection` | SQL Server connection string (use the `ProjectFlowApp` login) |
| `Jwt__SigningKey` | 64 random characters — **the API refuses to start without it** |
| `Jwt__Issuer` / `Jwt__Audience` | `ProjectFlow` / `ProjectFlow.Client` |
| `Cors__Origins__0` | the frontend origin, e.g. `https://your-frontend.example.com` |
| `Storage__Root` | a writable folder for uploaded documents, e.g. `D:\ProjectFlow\uploads` |
| `Bootstrap__SuperAdminEmail` / `Bootstrap__SuperAdminPassword` | first-run Super Admin only — **remove after the first start** |
| `Https__Redirect` | `true` when the API is reached over HTTPS, `false` behind a TLS-terminating proxy |
| `ApplyMigrationsOnStartup` | `false` in production — run `dotnet ef database update` yourself |
| `SeedOnStartup` | `true` (idempotent: permission catalogue and system roles) |

### Run

- **Windows**: `dotnet ProjectFlow.Api.dll` as a Windows Service, or host under IIS with the ASP.NET Core Module.
- **Docker**: `docker compose up --build` (set the `PROJECTFLOW_*` variables in `.env`).
- Put it behind nginx/IIS with TLS. The API already reads `X-Forwarded-For` / `X-Forwarded-Proto`.

### Verify

| Check | Expected |
|---|---|
| `GET /health` | `{"status":"ok"}` |
| `GET /health/ready` | `{"status":"ready"}` (503 if SQL Server is unreachable) |
| `POST /api/auth/login` with the bootstrap Super Admin | `accessToken` + `refreshToken` |
| `GET /api/customers` without a token | `401` |

---

## 3. Frontend

### GitHub Pages

1. Repo → Settings → Pages → Source: **GitHub Actions**.
2. Settings → Secrets and variables → Actions → Variables → `API_BASE_URL` = the API's public URL.
3. Push to `main` — `deploy-frontend.yml` builds with `VITE_BASE_PATH=/<repo>/` and deploys.

### nginx (self-hosted)

```bash
cd frontend
VITE_API_BASE_URL=https://api.example.com npm run build   # output in dist/
```

Serve `dist/` with the `nginx.conf` in this folder (it has the SPA fallback) and proxy
`/api` to the API if you prefer a single origin.

---

## 4. First run

1. Sign in as the bootstrap Super Admin.
2. **Companies → New company**: creates the company, its departments, its 15-stage workflow and its Company Admin.
3. Sign in as that Company Admin → create branches, departments and users.
4. Remove `Bootstrap__SuperAdminEmail` / `Bootstrap__SuperAdminPassword` from the environment.
5. Change the Super Admin password (Users screen).

---

## 5. Troubleshooting

| Symptom | Cause |
|---|---|
| API exits at start with "Jwt:SigningKey is missing or shorter than 32 bytes" | set `Jwt__SigningKey` |
| `401` on every call after login | the token expired and the refresh token was lost — sign in again; check the clock on the server |
| `CORS` error in the browser | `Cors__Origins__0` does not match the frontend origin exactly (scheme + host + port) |
| `health/ready` returns 503 | SQL Server unreachable — check the connection string, firewall and that the login can open the database |
| Pages site shows the login page but sign-in fails | `API_BASE_URL` still points at localhost, or the API is not reachable from the browser |
| 404 on refresh at `/projects/...` | the host has no SPA fallback (nginx `try_files` / Pages `404.html`) |
| "The INSERT statement conflicted with the UNIQUE constraint" | duplicate code/number in the same company — the API normally returns 409 first |
| Migration fails on `ALTER ROLE db_ddladmin` | the login lacks DDL rights — run the migration with a DBA login |
