# Dentist Portal — External Auth Design (G06, design-first per E-510-03)

Status: **S4 LANDED 2026-10-29** (clinic file exchange: upload/list/download
through the hardened pipeline, scope-forced, working-status gate, with
tests). Approvals stay out: no defined dentist-decision semantics (open
product question, not an implementation gap). All G06 aspects stay NOT_STARTED
until the slices below land with tests. This document is the required design
gate; it claims no implementation beyond the landed slices.

## Problem

External dentists (clinic staff) need a narrow portal: see their clinic's
cases, respond to follow-ups, track shipments. They must NEVER gain
organization powers, see other clinics, or traverse into lab-internal
workflows. A hidden-nav portal or a shared lab login is unacceptable
(security-sensitive: design first, then slice).

## Grounding

- ADR-0005: portal principals are **memberships with scopes, not special
  cases** (credential storage stays ASP.NET Core Identity; authorization lives
  in Application behind ports).
- ADR-0004 (multi-tenancy) + ADR-0017 (authorization): default-deny, forced
  clinic filter at the query layer, blindness tested.
- security-architecture.md already names the mechanism: dentist portal =
  forced clinic filter at query layer.
- E-510-03: no portal code before this design.

## Model

1. **Clinic-scoped dentist membership.** A `Membership` row with `BranchId =
   null`, org role = new `Dentist` role (catalog permissions: `portal.read`
   only + narrow case/shipment reads to be defined per slice — NO
   `users.*`, NO `*.manage`, NO finance/inventory/procurement).
2. **Clinic binding.** Membership ↔ clinic via the existing dentist roster
   (`Dentist` rows link clinic + contact). A dentist membership is valid for
   exactly one clinic: enforced by a `DentistPortalScope { MembershipId,
   ClinicId }` record (new table, M-slice) + a membership-middleware claim
   (`portal_clinic`). Every portal query re-checks scope server-side; a
   missing/foreign scope is a blind 404, never a list.
3. **Invitation.** Clinic staff are invited by clinic email (reuse
   `Invitation` flow with a dentist-role grant + clinic binding created at
   accept time). No self-registration into the portal.
4. **Portal routes (separate surface).** `/portal/*` routes with their own
   shell (no lab nav): cases of my clinic, case detail (limited fields —
   no internal cost/notes), shipment tracking (manual-tracking display only,
   E-510-04), follow-up replies. Each route requires the `portal_clinic`
   claim; direct-URL access without it redirects to login, never renders.
5. **Explicit non-capabilities.** No case creation/editing, no file upload
   (v1 — display only), no approval powers, no member/role/clinic management,
   no cross-clinic search, no exports. Anything beyond display + follow-up
   replies is a later slice with its own threat review.

## Threat model (abuse cases → regression tests per slice)

- Org-ID spoofing / path tampering → forced scope from server claims, never
  route params.
- Cross-clinic traversal (direct IDs) → per-row clinic re-check, blind 404s.
- Privilege creep (dentist role edited to add powers) → role catalog
  allowlist for portal roles; `roles.manage` holders cannot grant above the
  portal ceiling to scoped memberships (service guard).
- Session reuse across surfaces (lab session used on portal) → audience/box
  separation: portal tokens carry the clinic claim; lab endpoints reject
  clinic-scoped tokens for management routes.
- Enumeration (case numbers, clinic lists) → scoped lists only; unknown IDs
  indistinguishable from forbidden.

## Phased slices (each: backend + tests + UI + E2E, no bulk claims)

- S1: scope record + middleware claim + dentist role + invitation-with-binding.
- S2: read-only portal shell (my clinic's cases list + detail, forced filter).
- S3: shipment tracking display + follow-up replies.
- S4+: uploads/approvals only with per-slice threat review.

## Open questions (do not guess in code)

- OQ-1: dentist identity proofing (email-only vs clinic-verified onboarding).
- OQ-2: multi-clinic dentists (one membership per clinic vs multi-scope).
- OQ-3: session lifetime policy for external users (shorter than staff?).

## What this design does NOT do

No schema, no endpoints, no UI, no permissions granted, no test changes.
The next agent slices S1 only after confirming this doc is still current.
