# Feature 41 — ARCHITECTURE.md (Customer Success Intelligence)

## Canonical components → implementation map

| # | Component | Backend | Frontend | Data source |
|---|---|---|---|---|
| 1 | Clinic Activity | per-clinic evaluation (submissions, messages, tickets, feedback, overdue) | clinics table + detail | Case/CaseEvent/CaseNote/SupportTicket/CaseFeedback |
| 2 | Order Trends | status buckets + weekly trend series | orders KPI + trend bars | Case (Status, SubmittedAtUtc, DecidedAtUtc) |
| 3 | Interaction Metrics | clinic/lab message sides, ticket response median | interactions KPI | CaseNote (Kind=Message) + SupportTicket (FirstResponseAtUtc) via portal-scope side attribution |
| 4 | Satisfaction Feedback | aggregate stats + portal submit | satisfaction KPI | CaseFeedback (Score 1–5, append-only) |
| 5 | Complaints | open/resolved/rate from ticket lifecycle | complaints KPI | SupportTicket (Category=Complaint) |
| 6 | Service Quality | on-time completion/delivery rates, rework counts | quality KPI | Case DueDate vs DecidedAtUtc / Shipment DeliveredAtUtc; ProductionTask.Kind=Rework |
| 7 | Delays | overdue-now, completed-late, delivered-late, avg lateness | delays KPI | same timestamps, UTC calendar days |
| 8 | Retention Metrics | rule-based active/new/inactive/reactivated/at-risk | retention KPI + labels | submission history per clinic (90-day window) |
| 9 | Customer Segmentation | priority-ordered rule resolver + append-only history | segments KPI + per-clinic pills + history | CustomerSuccessRules + CustomerSegmentAssignments |
| 10 | Performance Dashboard | single overview payload | workspace with filters, trend, drill-down, follow-ups | all of the above |
| 11 | Data Accuracy | caps, exclusions, freshness, metric version | data-quality KPI + clock note | disclosed in every payload |
| 12 | Access Control | `customer-success.read` + org scope + portal feedback gates | 403 state, nav gating | PermissionCatalog, MembershipContext |

## One evaluation pass

`CustomerSuccessService.EvaluateAsync` loads bounded point projections
(clinics ≤500, each point list ≤20,000) and computes BOTH per-clinic evals
AND org-level aggregates from the same lists. Overview, clinic list,
drill-down, segments and data-quality all consume that single pass — the
same number can never diverge between surfaces.

## Segment history

`CustomerSegmentAssignments` (schema `analytics`, M118): one append-only row
per clinic per evaluation date (`RulesVersion`, `ReasonFlags`). Overview
reads persist today's assignments idempotently (unique index; conflicts
skipped). Old rows are never rewritten.

## Rules

`CustomerSuccessRules` (domain, pure): segment order with priorities,
thresholds (90-day window, 90-day gap, low-feedback ≤2, regular ≥2,
highly-active ≥8), follow-up ranking (complaint 8 > delay 4 > low-feedback 2
> inactive 1). "At-risk" is a documented rule label, never a churn claim;
no predictive models.

## Time semantics

All timestamps UTC; date grouping by UTC calendar date; weekly trend buckets
start Monday. Lateness = calendar-day difference between completion and
DueDate. No business-hours/SLA policy exists — stated in every data-quality
payload.

## Tenant isolation

Every store query is org-scoped with global query filters; the service
revalidates membership + org state per request; cross-org ids are blind
403s. Portal feedback is own-clinic only (blind 404) with writable-account
and completed-case gates. No anonymous endpoint.
