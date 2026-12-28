# Phase 1 — System Administration

The nine administration areas, where each one lives in the app, and how the Super Admin logins are managed from GitHub.

## The nine modules

| # | Module | Screen | API |
|---|---|---|---|
| 1 | Super Admin Dashboard | `/` (platform KPIs when signed in as Super Admin) | `GET /api/dashboard` |
| 2 | Super Admin Profile | `/profile` | `GET /api/auth/me`, `POST /api/auth/change-password` |
| 3 | Admin Management | `/super-admins` | `GET/POST /api/super-admins`, `/{id}/activate`, `/{id}/deactivate` |
| 4 | Role & Permission Management | `/admin/roles` | `/api/roles`, `/api/permissions` |
| 5 | Company Management | `/companies` | `/api/companies` (+ activate, deactivate, suspend, admin) |
| 6 | Department Management | `/admin/branches` (Departments section) | `/api/departments`, `/api/branches` |
| 7 | Employee Management | `/admin/users` | `/api/users` |
| 8 | Login & Session Management | `/sessions` | `/api/sessions`, `/api/sessions/login-history` |
| 9 | Audit Logs | `/audit-logs` | `/api/audit-logs` |

## Super Admin logins come from `superadmins.json`

The file `backend/ProjectFlow.Api/superadmins.json` is the source of truth for Super Admin accounts:

```json
{
  "superAdmins": [
    { "username": "superadmin",  "password": "ProjectFlow@2026", "fullName": "Platform Super Admin", "active": true },
    { "username": "superadmin2", "password": "Another@Password1", "fullName": "Backup Super Admin", "active": true }
  ]
}
```

**Edit the file on GitHub → restart the API → the accounts are updated.**

At start-up the API reads the file and, for every entry:

- creates the account if it does not exist, with the `SuperAdmin` role;
- sets the password to the one in the file when it differs;
- sets `active` (false = the account cannot sign in);
- makes sure the account is a platform account (no company).

The count in the Admin Management page is the number of entries: 1 entry → **Total super admins: 1**; add a second → **2**.

### Without a local pull (optional)

Set `SuperAdmins:Url` to the raw GitHub URL of the file:

```json
"SuperAdmins": {
  "File": "superadmins.json",
  "Url": "https://raw.githubusercontent.com/<owner>/<repo>/main/backend/ProjectFlow.Api/superadmins.json"
}
```

Then a restart of the API reads the file straight from GitHub. If the URL cannot be fetched the API falls back to the local file.

### Sign-in

The login box accepts the **username** or the **email** — `superadmin` / `ProjectFlow@2026` works as shipped.

### ⚠️ Passwords in the repository

`superadmins.json` is a plain file in the repository. Anyone who can read the repository can read those passwords.

- Keep the repository **private**, or
- change the password in the file to a strong unique one and use MFA (Security page), and
- turn on MFA for every Super Admin account.

Changing the password in the app (Profile page) is overwritten by the file at the next start — the file wins.

### Adding more Super Admins

- From GitHub: add another object to the `superAdmins` array (as above) and restart the API.
- From the app: **Admin Management → Add super admin** (stored in the database, source shows "Created in the app").

### Deactivating

Set `"active": false` in the file, or use the Deactivate button in Admin Management.
