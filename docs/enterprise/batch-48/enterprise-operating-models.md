# Enterprise Operating Models

Classification: VERIFIED | IMPLEMENTED | PROPOSED | DECISION REQUIRED | UNSUPPORTED

## Model A — Independent organizations: SUPPORTED TODAY (VERIFIED)

Each laboratory operates independently with its own users, cases, clinics, assets, workflows, inventory, permissions, subscription/entitlement placeholders. Tenant == OrgId + fail-closed filters + per-org roles + blind 404. Proven by `ClinicIsolationTests`, `EnterpriseTenantIsolationTests` (multi-org independence, no privilege carryover).

## Model B — Multi-site organization: SUPPORTED VIA BRANCH (VERIFIED, no new entity)

One org operates multiple branches via `org.Branches` + `Membership.BranchId?` staffing scope + `branches.manage` governance. `Branch{Name,IsActive}`, deactivate blocked if scoped members exist; no deletion. IMPLEMENTED: `OrganizationService.CreateBranch/DeactivateBranch/ListBranches`. Do NOT create a new Branch entity — it exists. Limitation: no row-level branch filter (staff scoping is administrative, not an isolation boundary). Location-specific equipment/work-centers/inventory scoping by branch does not exist (PROPOSED, needs evidence).

## Model C — Enterprise group (parent company): NOT SUPPORTED (DECISION REQUIRED)

- UNSUPPORTED — No `ParentOrganization`/`OrganizationGroup` hierarchy, no shared administration, no consolidated reporting across orgs, no org-level policies spanning tenants, no independent-vs-shared subscription model (SaaS absent), no delegated cross-org administration, no cross-org visibility.
- Any of the above requires explicit Product approval + domain model + ownership semantics + migration + tests. Do NOT assume same-email-domain or shared user implies grouping. A user with memberships in N orgs gets N independent sessions (re-login per `organizationId`); JWT binds one `membership_id+org+mv`.

## Model D — Organization service providers (lab ↔ external clinics): SUPPORTED VIA CLINIC MODEL (VERIFIED)

`Clinic` (customer account, `OrgId,Code,IsActive`) + `Dentist` roster + price overrides + cases/orders/finance keyed by `ClinicId`; portal clinic-scope (`DentistPortalScope`, ceiling) exposes only own clinic rows with blind 404. No unrelated-clinic leakage (portal forces server-side `clinicId`). Staff-in-org visibility across that org's clinics is by design (not a leak). Multi-org clinic sharing (one clinic row visible in two orgs) is UNSUPPORTED and not desired without approval.
