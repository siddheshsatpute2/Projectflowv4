# Database scripts

The authoritative schema is the EF Core model (`backend/ProjectFlow.Infrastructure/ProjectFlowDbContext.cs`)
applied through EF migrations:

```bash
cd backend/ProjectFlow.Api
dotnet ef migrations add InitialCreate --project ../ProjectFlow.Infrastructure --startup-project .
dotnet ef database update --project ../ProjectFlow.Infrastructure --startup-project .
```

- `schema/001_baseline.sql` — the original hand-written baseline (Customers + AuditLogs). Kept for reference only.
- `audit/002_customer_direct_change_trigger.sql` — optional trigger that audits direct SQL edits on `dbo.Customers`.
  Review the notes in `docs/DATABASE.md` before enabling it.
- `seed/` — no production seed data. Permissions, system roles and the first Super Admin are seeded by the API at start-up.
