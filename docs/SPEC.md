# ProjectFlow — full specification (master checklist)

The complete module list agreed for the ERP. Status: ✅ built · ⚠️ partial · ❌ to build.

## Status snapshot — 29 Dec 2026 (~57% overall)

| # | Module | % |
|---|---|---|
| 1 | Secure access | 90 |
| 2 | Super Admin & administration | 85 |
| 3 | Employee & user management | 35 |
| 4 | Customer management | 60 |
| 5 | Vendor & supplier | 40 |
| 6 | Purchase orders | 80 |
| 7 | Project management | 80 |
| 8 | Engineering & design | 55 |
| 9 | Material management | 45 |
| 10 | Production management | 60 |
| 11 | Quality | 55 |
| 12 | Document management | 55 |
| 13 | Inventory & warehouse | 45 |
| 14 | Procurement | 60 |
| 15 | Planning & scheduling | 25 |
| 16 | Finance & cost | 35 |
| 17 | Reports & analytics | 60 |
| 18 | Notifications | 50 |
| 19 | System administration & deployment | 70 |

Built since the last snapshot: Quality (inspections + NCRs), Procurement (requisitions, RFQs, quotations, GRN), Reports (4 reports + CSV export), System settings (numbering, currency, fiscal year, payment terms), owner-level Super Admin (entitlements, force sign-out, impersonation).

---|---|---|
| 1 | Secure access | 90 |
| 2 | Super Admin & administration | 80 |
| 3 | Employee & user management | 35 |
| 4 | Customer management | 60 |
| 5 | Vendor & supplier | 40 |
| 6 | Purchase orders | 80 |
| 7 | Project management | 80 |
| 8 | Engineering & design | 55 |
| 9 | Material management | 45 |
| 10 | Production management | 60 |
| 11 | Quality | 5 |
| 12 | Document management | 55 |
| 13 | Inventory & warehouse | 45 |
| 14 | Procurement | 0 |
| 15 | Planning & scheduling | 25 |
| 16 | Finance & cost | 35 |
| 17 | Reports & analytics | 25 |
| 18 | Notifications | 50 |
| 19 | System administration & deployment | 60 |

UI/UX: theme system (5 presets, light/dark/system, density, per user), collapsible sidebar, global search, breadcrumbs, redesigned dashboard — done. Role-specific dashboards, reusable component library, Tasks/Reports/Payments pages still to build.

---|---|---|
| 1 | Secure access | 90 |
| 2 | Super Admin & administration | 75 |
| 3 | Employee & user management | 35 |
| 4 | Customer management | 60 |
| 5 | Vendor & supplier | 40 |
| 6 | Purchase orders | 80 |
| 7 | Project management | 80 |
| 8 | Engineering & design | 55 |
| 9 | Material management | 45 |
| 10 | Production management | 40 |
| 11 | Quality | 5 |
| 12 | Document management | 55 |
| 13 | Inventory & warehouse | 45 |
| 14 | Procurement | 0 |
| 15 | Planning & scheduling | 25 |
| 16 | Finance & cost | 35 |
| 17 | Reports & analytics | 25 |
| 18 | Notifications | 50 |
| 19 | System administration & deployment | 55 |


## 1. Secure access

| Item | Status |
|---|---|
| Login screen: logo, app name, username/email, password, show/hide, remember me, login button, error messages, lockout message | ✅ (forgot-password link is text only) |
| Credential check, password hashing (ASP.NET Core Identity), JWT access tokens, token validation | ✅ |
| Refresh tokens (rotation, revocation, reuse detection), session expiry, logout | ✅ |
| Account lockout after configurable failed attempts (5 attempts / 15 min) | ✅ |
| Password reset using verified identity | ❌ (needs email delivery) |
| Session tracking: User ID, username, login time, logout time, IP, device, status, session id | ✅ `LoginHistory` (+ `SessionId`, `LogoutAtUtc`) |
| No plaintext passwords / secrets / refresh tokens in audit logs | ✅ (only hashes stored) |

## 2. Super Admin & administration

| Item | Status |
|---|---|
| Super Admin dashboard: users, active/inactive users, administrators, customers, projects, active projects, pending approvals, recent logins, system activity, security alerts | ✅ |
| Admin management fields (admin id, full name, email, phone, username, department, role, status, created date) | ⚠️ phone/department not on the form |
| Create / update / activate / deactivate admin, reset password, login history, activities | ⚠️ create + activate/deactivate + login history; update/reset password to build |
| Roles: Super Admin, Admin, Project Manager, Purchase Manager, Design Engineer, Production Manager, Quality Inspector, Store Manager, Finance Manager, Employee, Customer | ⚠️ 5 system roles + custom roles |
| Permission catalogue (View, Create, Edit, Delete, Approve, Export, Manage) | ✅ |

## 3. Employee & user management

| Item | Status |
|---|---|
| Personal: employee id, name, photo, DOB, gender, phone, email, address | ❌ (only name/email/phone) |
| Professional: department, designation, joining date, reporting manager, employee type, status, shift, role | ❌ (department, branch, role exist) |
| Account: username, password reset, login status, permissions | ✅ partial |
| Add / edit / deactivate, assign department, assign manager, create login, activity, documents | ⚠️ add/edit/deactivate/role; rest to build |

## 4. Customer management

| Item | Status |
|---|---|
| Basic: customer id, company name, code, registration number, GSTIN, PAN, industry, website | ⚠️ code, name, GSTIN |
| Contacts: primary contact, designation, email, mobile, alternate, office phone | ⚠️ contact person, email, phone |
| Address: registered, billing, shipping, city, state, country, PIN | ⚠️ single address block |
| Commercial: currency, payment terms, credit period, tax details, communication method | ❌ |
| Representatives (multiple), documents, PO history, projects, transaction history, reports | ⚠️ PO/project history + outstanding |
| Profile tabs: Overview, Contacts, Projects, Purchase Orders, Documents, Commercial, Activity | ⚠️ one page |

## 5. Vendor & supplier management — ⚠️ vendor master (code, GSTIN, PAN, contact, address, bank details restricted, payment terms, currency, category, rating, status) + approval built; certificates, quotations, supplier POs, deliveries, performance reports to build

## 6. Purchase order management

| Item | Status |
|---|---|
| General: internal PO id, customer, customer PO no., PO date, receipt date, project name, customer representative, buyer, currency, revision, status, quantity, total value | ✅ (receipt date missing) |
| Confirmation: required, status, confirmed by, date, remarks, approval document | ⚠️ status only |
| PO line items (item code, description, qty, unit, unit price, total, delivery date, revision) | ✅ `/api/purchase-orders/{id}/lines` + Line items section on the PO dialog (PO totals recalculated from the lines; blocked once approved) |
| Revisions preserved, never overwritten | ✅ `PurchaseOrderRevisions` |
| Upload PO PDF, submit, approve, revise, cancel, link to project, ordered vs delivered | ⚠️ revision/approval/project link; PDF upload + lines to build |

## 7. Project management

| Item | Status |
|---|---|
| Project info: id, name, customer, PO, description, manager, department, start, planned completion, actual completion, priority, status | ✅ |
| Statuses (15, configurable, controlled transitions) | ⚠️ 8 statuses, not configurable |
| Project dashboard: qty, completed, pending, current stage, overall progress, manager, planned completion, delayed activities, pending approvals, recent activity | ✅ |
| Create, assign employees, assign managers, link POs, milestones, progress, documents, remarks, revisions, history, reports | ⚠️ most; milestones/revisions to build |
| **Planning**: plan assigned to, target completion, weightage, time required, critical %, then locked | ✅ `/api/projects/{id}/plan` + Planning section on the project page (Draft → Locked, unlock needs Projects.Approve) |

## 8. Engineering & design — ⚠️ drawings with revision control and approval workflow (Draft → Submitted → UnderReview → Approved / Rejected, new revision) built; drawing file upload / comparison / confidential access to build

## 9. Material management — ⚠️ material master + stock movements built; project requirements, reservation, heat/batch traceability, certificates to build

## 10. Production management — ⚠️ stages + per-project stage tracking + weighted progress; work orders (start/pause/resume/complete) and operations (machine, planned/completed/rejected qty, downtime, status) built; daily reports, machine registry to build

## 11. Quality management — ⚠️ inspections (incoming / in-process / final, parameter, spec, actual measurement, pass/fail) and NCRs (severity, corrective action, close) built; certificates, CAPA workflow to build

## 12. Document management — ⚠️ upload/download/version built; categories, preview, archive to build

## 13. Inventory & warehouse — ⚠️ materials + stock ledger built; warehouses, racks, batches, transfers, audits to build

## 14. Procurement — ⚠️ requisitions (lines, submit, approve/reject), RFQs with vendor quotations and award, goods receipt notes built; supplier PO conversion and supplier invoice to build

## 15. Planning & scheduling — ⚠️ project plan (assigned to, target date, weightage, hours, critical %, lock) built; schedules, machine/employee allocation, capacity, bottlenecks to build

## 16. Finance & cost — ⚠️ invoices + payments built; project budget, cost heads, profitability, supplier payments to build

## 17. Reports & analytics — ⚠️ dashboard KPIs + charts, and report screens (projects, purchase orders, billing, quality) with date filters, summaries and CSV export built; PDF export to build

## 18. Notifications — ⚠️ in-app notifications built; email, preferences, escalations to build

## 19. System administration & deployment — ⚠️ audit trail, backups, health checks, CI/CD and tenant settings (numbering prefixes, currency, fiscal year start, payment terms) built; configurable statuses and approval workflow settings to build

## Navigation (target)

Dashboard · Customers · Vendors · Purchase Orders · Projects · Engineering · Materials · Production · Quality · Documents · Inventory · Finance · Reports · Notifications · Settings · Audit Logs

Current sidebar: Dashboard · Customers · Purchase Orders · Projects · Inventory · Invoices · Dispatches · Approvals · Notifications · My Profile · Admin Management · Company Management · Roles & Permissions · Departments & Branches · Employees · Login & Sessions · Audit Logs · Security.

## Every module follows the same shape

Dashboard · list (search, filters, pagination) · create · details · edit · deactivate · validation · permissions · audit · documents · export · history.
