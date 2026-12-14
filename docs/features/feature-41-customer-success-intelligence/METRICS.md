# Feature 41 — METRICS.md (metric dictionary)

Every number on the customer-success workspace cites one of these
definitions. Formulas are implemented once in `CustomerSuccessService`; the
metric catalog entries (`cs.overview`, `cs.clinic`, catalog v2) link here.

## Window

Default 90 days (UTC calendar dates), max 366; `from ≤ to` enforced
server-side (422 otherwise).

## Orders (`OrderTrendSummary`)

| Metric | Numerator | Denominator / rule |
|---|---|---|
| Submitted | cases with `SubmittedAtUtc` in window | — |
| Accepted | `Status=Accepted` with `DecidedAtUtc` in window | — |
| Completed | `Status=Completed` with `DecidedAtUtc` in window | — |
| Delivered | shipments with `DeliveredAtUtc` in window | — |
| Rejected / Cancelled | status + decision timestamp in window | — |
| Awaiting acceptance | `Status=Submitted` now | current snapshot |
| Revised | events `case.revised` / `case.design-revision-created` in window | revisions never counted as new orders |

## Interactions

- Clinic messages: `CaseNote` Kind=Message authored by a portal-scoped
  membership. Lab messages: the rest. Internal kinds (Decision/Approval)
  excluded entirely.
- Clinic tickets: tickets created by portal-scoped memberships.
- Median first response: calendar hours between `CreatedAtUtc` and
  `FirstResponseAtUtc` on clinic-created tickets; missing stamps counted and
  excluded (disclosed). No SLA/business-hours policy exists.

## Satisfaction

`CaseFeedback` rows (score 1–5, append-only): count, average (labeled
indicative when n<3), low-score count (score ≤2, matches the G40 recovery
rule). No feedback ≠ neutral — insufficient is stated explicitly.

## Complaints

`SupportTicket` with `Category=Complaint`: total/open/resolved; resolution
rate = resolved/total (percent, null when zero); missing resolved stamps
counted. Escalation is not a modeled ticket state — expressed via
priority/age, not invented.

## Service quality

- On-time completion %: completed cases with DueDate where
  `DecidedAtUtc.date ≤ DueDate` (samples + excluded-missing-due disclosed).
- On-time delivery %: delivered shipments on cases with DueDate where
  `DeliveredAtUtc.date ≤ DueDate`.
- Rework tasks: `ProductionTask.Kind=Rework` created in window
  (+ completed case count as context, never a rate without both).

## Delays

- Currently overdue: open (Draft/Submitted/Accepted) cases with
  `DueDate < today`.
- Completed late: completed cases with `DecidedAtUtc.date > DueDate`.
- Delivered late: delivered shipments with `DeliveredAtUtc.date > DueDate`.
- Average lateness: calendar days late over completed-late samples.

## Retention (operational, not commercial)

Eligible population = clinics; observation window 90 days.
- Active = any submission in window (excludes new/reactivated labels).
- New = first-ever submission in window.
- Inactive = last submission >90 days ago, no at-risk signals.
- Reactivated = submission in window after a >90-day gap.
- At-risk = inactive AND (open complaint OR low recent feedback) — rule
  label, not churn. No subscription/revenue retention is modeled (Feature 45).

## Segments

Mutually exclusive, priority-ordered (insufficient-data → new → at-risk →
reactivated → highly-active → regular → low-activity → inactive);
thresholds in `CustomerSuccessRules`. History appended daily per clinic.

## Data accuracy

Caps (clinics 500; point lists 20,000) reported as cap-hit flags; completed
cases without `DecidedAtUtc` excluded and counted; `LastSourceEventAtUtc`
= max observed source timestamp; `MetricVersion` = catalog/rules version (2).
