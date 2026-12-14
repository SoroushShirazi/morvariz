# Phase 36 — Account and access governance

## Account lifecycle

| From | To | Permission | Preconditions | Reason |
|---|---|---|---|---|
| Onboarding | PendingVerification | `crm.write` | — | optional |
| Onboarding | Closed | `crm.deactivate` | — | required |
| PendingVerification | Onboarding | `crm.deactivate` | — | required |
| PendingVerification | Active | `crm.write` | Verification = Verified; clinic active | optional |
| PendingVerification | Closed | `crm.deactivate` | — | required |
| Active | Restricted | `crm.deactivate` | — | required |
| Active | Dormant | `crm.deactivate` | — | required |
| Active | Closed | `crm.deactivate` | — | required |
| Restricted | Active | `crm.deactivate` | Verified; clinic active | required |
| Restricted | Closed | `crm.deactivate` | — | required |
| Dormant | Active | `crm.deactivate` | Verified; clinic active | required |
| Dormant | Closed | `crm.deactivate` | — | required |
| Closed | Active | `crm.deactivate` | Verified; clinic active | required |

- Self-transitions are rejected.
- Any other transition is a conflict.
- Activation stamps `ActivatedAtUtc` once; reopen keeps the original timestamp.
- `Clinic.IsActive` remains the operational authority. Account activation is
  blocked while the clinic is inactive.
- The account lifecycle does **not** yet gate the dentist portal; membership and
  portal scope remain the current portal authority. That integration is future
  work and is not claimed.

## Verification

- `Verified` is an explicit authorized internal record with a note; it is not
  inferred from email ownership, domain age or practitioner claims.
- Removing verification is rejected while the account is Active, Restricted or
  Dormant. Restrict/close first.
- Closed accounts cannot change verification.
- No professional licence or legal verification is claimed.

## Relationship owner

- Must be an active member of the same organization.
- Assignment/reassignment requires a 3–500 character reason.
- Every change is an append-only `OwnerChanged` event.
- The owner can be unassigned (no row update endpoint for null in this slice;
  initial accounts are unassigned).
- Owner leaving the organization is not automatically reassigned; the account
  remains functional and the gap is visible. Automatic handover is future work.

## Customer code and duplicate review

- Optional, max 40 characters, unique per organization when present.
- Customer code cannot change after the account is Closed.
- Duplicate warnings use exact code, normalized name, email and phone; no fuzzy
  match and no automatic merge.
- A confirmed duplicate link is displayed for review; merge/split preserves
  history and is not implemented yet.

## Tenant, branch and record scope

- Every account has one `OrgId`; every clinic reference is re-checked in that org.
- List/detail/read and every mutation return blind 404 for another tenant.
- Branch scoping is inherited from clinic/case domains; this profile does not
  broaden branch access.
- Owner assignment does not grant the owner access to all cases of the clinic;
  case visibility remains governed by the existing case/portal rules.

## Roles and permissions

- `crm.read`: list/detail/duplicates/history.
- `crm.write`: account metadata, owner assignment, verification, forward
  onboarding transitions.
- `crm.deactivate`: restriction, dormancy, closure, and reopen. This mirrors the
  existing clinic deactivation authority.
- Organization owner retains the existing owner bypass in `MembershipContext`;
  non-owner boundaries are enforced by the service.

## History

`CustomerAccountEvents` records `Created`, `CodeChanged`, `TypeChanged`,
`OwnerChanged`, `VerificationChanged` and `StatusChanged` with actor, timestamp
and optional note. No event is deleted. The account profile is retained after
closure; no physical deletion endpoint exists.

## Backfill

Existing clinics were backfilled once by M114:

- Status `Active` when `Clinic.IsActive = 1`, otherwise `Closed`.
- Type `Clinic`, verification `Unverified`.
- No owner, activation date or actor was invented.
- New clinics start `Onboarding` with a `Created` event.

## Not implemented

- Account merge/split.
- Account hierarchy/permission inheritance (`ClinicGroup` is a label only).
- Individual-dentist account identity.
- Automatic owner reassignment on membership loss.
- Portal access gated by account restriction/closure.
- Account-level export/anonymisation workflow.
