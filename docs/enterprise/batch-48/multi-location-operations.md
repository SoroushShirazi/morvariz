# Multi-Location Operations

Classification: VERIFIED | PROPOSED | DECISION REQUIRED

## Distinct concepts (VERIFIED — do not conflate)

- `Branch` (`org.Branches`): lab-internal operating site / staffing scope. `Membership.BranchId?` optionally scopes staff. Managed with `branches.manage`. No row-level branch filter; not an isolation boundary.
- `Clinic` (`crm`): external customer account (`Code` UQ, roster, price overrides). Cases/orders/finance keyed by `ClinicId`. Portal isolation is per-clinic.
- A clinic is NOT a laboratory branch. Never substitute one for the other.

## What multi-location needs are covered today

- Multiple customer locations: YES (unbounded clinics per org).
- Internal staffing by site: PARTLY (branch assignment + branch-scoped member listing; deactivation blocked while staff scoped).
- Location-specific teams/equipment/work-centers: PROPOSED — teams exist only as assignments/roles, equipment has no site field, no work-center entity. Needs evidence before modeling.
- Location-scoped reporting: PROPOSED — reporting is org-wide or per-clinic (portal); no branch-scoped aggregates.
- Location-specific inventory/workflow config: UNSUPPORTED — no per-site stock or workflow settings (see configuration governance).

## Decision required

Do not create geographical hierarchies without evidence. If site-level stock, equipment, or reporting is required, approve the domain model (site field vs separate entity), ownership semantics, and backfill before any migration.
