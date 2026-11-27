# KPI Catalog — Dashboard-Shipped Metrics (MP04)

Every Home KPI carries its definition in `hint` (kpi*Def keys) + drill-down. Sources are live list endpoints with `pageSize=1` server totals (bounded), unless noted. Scope: current org; restricted dashboard hides manager-scope KPIs rather than fabricating zeros. No comparisons are shown (no period-over-period on Home — avoids incomparable values); no rates without denominators; zero means zero, missing means `—`/skeleton.

| ID | Label | Definition | Source | Date semantics | Scope | Permission | Drill-down |
|---|---|---|---|---|---|---|---|
| kpi.members | Active members | Count of active roster members | `GET /members` | current state | org | hidden when restricted | `/members` |
| kpi.invites | Pending invites | Outstanding invitations | `GET /invitations` | current state | org | hidden when restricted | `/invitations` |
| kpi.clinics | Clinics | Included clinics total | `GET /clinics?includeInactive` | current state | org | hidden when restricted | `/clinics` |
| kpi.catalog | Catalog items | Included catalog items | `GET /catalog/items?includeInactive` | current state | org | hidden when restricted | `/catalog` |
| kpi.branches | Active branches | Active branches | `GET /branches` | current state | org | hidden when restricted | `/branches` |
| kpi.audit | Audit events | Sampled-trail total (labeled sampled) | `GET /audit?pageSize=100` | trailing sample window | org | hidden when restricted | `/audit` |
| kpi.openCases | Open cases | Cases not closed | `GET /cases?includeClosed=false&pageSize=1` (total) | current state | org | cases.read (server) | `/queue` |
| kpi.overdue | Overdue cases | Past-due open cases | `...&due=overdue&pageSize=1` | deadline < today (server) | org | cases.read | `/queue?due=overdue` |
| kpi.week | Due-week cases | Due within 7 days (includes overdue; middle segment net) | `...&due=week&pageSize=1` | deadline window (server) | org | cases.read | `/queue?due=week` |
| kpi.myTasks | My open tasks | Assigned to me, open | `GET /tasks?assignedTo=me` | current state | me | tasks.read | `/queue?view=tasks&assignedTo=me` |
| kpi.unassigned | Unassigned tasks | Open + no assignee | `...?assignedTo=unassigned` | current state | org | tasks.read | `...?assignedTo=unassigned` |
| kpi.blocked | Blocked work | Tasks with Blocked status | `...?taskStatus=Blocked` | current state | org | tasks.read | `...?taskStatus=Blocked` |
| kpi.submitted | Submitted cases | Status Submitted | `GET /cases?status=Submitted` | current state | org | cases.read | `/cases?status=Submitted` |
| kpi.completed | Completed cases | Status Completed + closed | `...?status=Completed&includeClosed=1` | event (completion stamp) | org | cases.read | `/cases?status=Completed&includeClosed=1` |
| kpi.pendingQc | Awaiting inspection | Pending QC queue total | `GET /quality/pending-inspections?pageSize=1` | current state | org | quality.read (hidden when restricted) | `#quality` |

Governed backend (Analytics page, Batch94 `MetricCatalog` v1, 17 metrics: cases.active/completed, tasks.by-state, units.completed, ops.completed, cycle.case-to-delivery, inspections.total/fail-rate, ncr.open, stock.onhand, material.consumed, invoices.by-status, finance.outstanding, clinics.active-cases, supplier.received, branches.cases, data-quality.findings) is the reference for cross-module numbers; Home KPIs intentionally duplicate nothing from it — each figure has one owner. Limitations: activity bars are sampled-trail (≤100 rows, labeled); case-flow buckets are UTC-day history (disclosed); commercial mix counts categories (counts, never revenue); no financial totals on Home (finance lives in the governed Analytics tab with currency-split outstanding).
