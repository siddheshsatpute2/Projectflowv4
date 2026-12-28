# Client requirements — from the kickoff meeting notes

Source: notes taken during the kick-off Zoom call. This file is the single checklist we build against.
Status values: **Done** (built and wired), **Partial** (some of it exists), **To build**.

## 1. Customer

| Requirement | Where | Status |
|---|---|---|
| Customer details (name, code, contact person, email, phone, address, country, GSTIN, status) | `Customers` table, `/api/customers`, Customers page | Done |
| Customer history (projects, purchase orders, outstanding) | `GET /api/customers/{id}` | Done |

## 2. Purchase order from the customer

| Requirement | Where | Status |
|---|---|---|
| Customer, PO confirmation status, revision number | `PurchaseOrders.ConfirmationStatus`, `CurrentRevision` | Done |
| Customer representative, name of project, PO number, buyer name, currency, PO quantity | `PurchaseOrders` columns | Done |
| PO value, PO date, delivery date, terms, remarks | `PurchaseOrders` columns | Done |
| Revision history kept, previous revisions never overwritten | `PurchaseOrderRevisions` (snapshot per revision) | Done |
| Approved PO is locked | `PUT /api/purchase-orders/{id}` returns 409 when approved | Done |
| PO approval (submit → approve / reject) | `/submit`, `/approve`, `/reject` | Done |
| PO PDF attachment per revision | `PurchaseOrderRevision.AttachmentFileName/Path` — upload UI not built | Partial |

## 3. Project status and the manufacturing process

| Requirement | Where | Status |
|---|---|---|
| Stages: Design → Design Approval Process → Detailed Drawing → Raw Material Procurement → Material Inspection → Cutting → Turning → Milling → Grinding → Assembly → Quality Inspection → Final Approval → Billing → Dispatch → Project Completion | `WorkflowStages` seeded per company (15 stages) | Done |
| Tracking the process for a particular project | `ProjectStages` + `PUT /api/projects/{projectId}/stages/{stageId}` + Project detail page | Done |
| Stage status, %, assignee, dates, remarks, approval flag | `ProjectStages` columns | Done |
| Stage dependencies (next stage cannot start until previous is done) | `StageDependencies` + override flag | Done |
| Add / reorder / configure stages per company | table + seed only — **no workflow designer screen** | To build |

## 4. Planning

| Requirement | Status |
|---|---|
| Planning record per project | **To build** — no `ProjectPlan` entity yet |
| Target date of completion | Project has `ExpectedCompletionDate`; per-stage `TargetDate` — Done |
| Plan assigned to (person / department) | **To build** |
| Weightage / how much time is required to complete | Stage `Weight` exists for progress maths — planning-level weightage **To build** |
| Critical percentage | **To build** |
| After planning is confirmed, the plan is locked | **To build** |

## 5. Billing

| Requirement | Where | Status |
|---|---|---|
| Billing data (invoice no., date, tax, total, paid, outstanding) | `Invoices`, `/api/invoices` | Done |
| Billing report (per project / per customer / period) | `/api/invoices/summary` exists — report screen **To build** | Partial |

## 6. Dispatch

| Requirement | Where | Status |
|---|---|---|
| Dispatch status, qty, date, transport, vehicle, tracking, delivery status | `Dispatches`, `/api/dispatches` | Done |
| Dispatch approval before dispatch | `ApprovalRequests` exists; not wired to dispatch | To build |

## 7. Task management

| Requirement | Where | Status |
|---|---|---|
| Tasks per project | `Tasks`, `/api/tasks` | Done |
| Who is the project manager | `Project.ManagerId` | Done |
| Who assigned the task (assignment report) | `TaskItem.CreatedBy` stored — **report screen not built** | Partial |
| Authorized person for the particular task | Task has `AssigneeId`; per-task authorisation **To build** | Partial |
| My tasks / pending tasks view | `/api/tasks?mine=true`, dashboard tile — full screen **To build** | Partial |

## 8. Monitoring

| Requirement | Status |
|---|---|
| Project start time / end time | `StartDate`, `ExpectedCompletionDate`, `ActualCompletionDate` — Done |
| Quantity | `Project.Quantity` — Done |
| QA check + approval | `QualityInspections` table only — **no API, no screen** | To build |
| Project status board (project-wise, who works on what, what is pending) | Dashboard has parts — dedicated board **To build** | Partial |

## 9. Every page / level shows a summary in %

- Percentage complete and pie charts on every module page — **To build** (dashboard has charts; module pages need their own summary strip).

## 10. Platform

| Requirement | Status |
|---|---|
| Multi-tenant (company isolation) | Done — `Company` + global query filters |
| Admin hierarchy: Super Admin / Company Admin / Department Admin / Employee | Done — `docs/ADMIN_STRUCTURE.md` |
| Deployment model | Documented in `README.md` (API host, SQL Server, GitHub Pages frontend) — Done |

---

## Build order (one module at a time)

| # | Step | Status |
|---|---|---|
| 1 | **Login screen** — sign in, remember me, session expiry, build stamp | **Done** |
| 2 | Company + user administration (Super Admin → company → admin → branch/department/users) | Next |
| 3 | Customers | |
| 4 | Purchase orders + revisions + approval | |
| 5 | Project creation from PO + project list | |
| 6 | Manufacturing stages + tracking screen | |
| 7 | **Planning**: weightage, time, critical %, lock | |
| 8 | Tasks + assignment + who-assigned report | |
| 9 | QA check + approval | |
| 10 | Billing + billing report | |
| 11 | Dispatch + delivery status | |
| 12 | Reports + per-page % summary / pie charts | |
| 13 | Deployment (API host, SQL Server, Pages) | |

Each step ends with: build passes, page rendered and checked, then move to the next.
