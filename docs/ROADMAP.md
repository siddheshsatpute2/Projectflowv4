# Roadmap

## Done

- **Foundation** — repository, EF Core model, tenant context, audit writer, customer module.
- **Identity** — ASP.NET Core Identity, JWT login/refresh/logout, refresh-token rotation, login history, lockout.
- **Tenancy & RBAC** — companies, branches, departments, users, roles, permission catalogue, per-user overrides, `[HasPermission]`.
- **Commercial** — customers (full record), purchase orders with revisions and approvals, project generation.
- **Execution** — 15-stage manufacturing workflow with dependencies and weighted progress, tasks.
- **Inventory** — material master, stock movements, low-stock alerts.
- **Fulfilment** — invoices with payments, dispatches with delivery status.
- **Platform** — approvals, notifications, documents, audit log viewer, role dashboards.
- **Quality** — xUnit integration tests for auth, authorization, tenant isolation and the PO → project workflow.

## Next

- **Real-time** — SignalR hub for notifications and stage updates; transactional outbox so notifications are
  published only after commit.
- **Direct-SQL reconciliation** — Change Tracking / CDC worker plus the audit trigger with `SESSION_CONTEXT`.
- **Quality module UI** — inspection records are modelled; add the screens and approval flow.
- **Workflow designer UI** — stages and dependencies are editable in the database; add the drag-and-drop editor.
- **Reporting** — export to Excel/PDF for projects, billing and inventory.
- **Documents UI** — upload and download screens for PO PDFs, drawings and inspection reports.
- **Hardening** — MFA, password reset, email delivery, audit-log immutability at the database level.
