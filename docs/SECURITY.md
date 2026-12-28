# Security

## Implemented

- TOTP two-factor authentication (authenticator app) — `/api/auth/mfa/setup`, `/enable`, `/disable`, `/verify`;
  the code step uses a short-lived token on a separate audience so it can never call the API.
- Department-level scoping for Department Admins (projects, tasks, users, materials).

- ASP.NET Core Identity password hashing, lockout (5 attempts / 15 minutes), unique email.
- JWT access tokens (HS256, 20 minutes) with issuer/audience/lifetime validation; no inbound claim mapping.
- Refresh tokens: 64 random bytes, stored as SHA-256 hash, rotated on every refresh, revoked on logout,
  reuse of a rotated token revokes the whole family.
- Login history for every success and failure (user, IP, user agent, reason).
- Permission-based authorization enforced on the API (`[HasPermission]`), deny-overrides-allow.
- Tenant isolation through EF global query filters; branch scoping for Branch Admin.
- Parameterised queries only (EF Core LINQ).
- CORS restricted to configured origins; rate limiting on the auth endpoints (10 requests/minute).
- File uploads: extension allow-list, 25 MB cap, tenant-scoped storage folder, generated file names.
- Uniform JSON error responses; stack traces never sent to the client.
- Secrets are read from user-secrets / environment variables; the repository contains no connection string or key.
- The API refuses to start without a signing key of at least 32 bytes.

## Before client deployment

- [ ] Generate the `InitialCreate` migration and run `dotnet ef database update` (do not rely on `EnsureCreated`).
- [ ] Put the API behind HTTPS and a reverse proxy with security headers.
- [ ] Rotate the bootstrap Super Admin password and remove the `Bootstrap:*` settings after first run.
- [ ] Enable MFA for privileged roles; add password reset and email delivery.
- [ ] Restrict SQL Server to a private network with a least-privilege login.
- [ ] Deny UPDATE/DELETE on `AuditLogs` for the application login and run a separate audit operator.
- [ ] Configure SQL Server Audit or Change Tracking for direct database changes.
- [ ] Configure backups, restore drills and monitoring.
- [ ] Independent security review / penetration test.
