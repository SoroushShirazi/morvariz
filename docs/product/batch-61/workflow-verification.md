# Workflow Verification (Full Path: UI → API → Service → Domain → DB → Response → UI)

Method: each workflow exercised through the questions below against source + the 24-test Batch 61 re-run (CaseFlow, Production, DentistPortal, Governance, Stabilization suites — all green) plus the standing 366-suite evidence for unchanged code.

## Auth/session
Startable from Login UI: yes (email+password, OTP, org picker, resend, recovery links). Endpoint→service mapping verified (`AuthEndpoints` → `AuthService` + `OtpService`). Validation correct (request DTOs + server rules). Perms: anonymous except change-password/otp-link (authenticated). Tenant: pre-auth user scope, post-login membership binding. Rules enforced server-side (generic failures, lockout, reuse-revoke). Persistence correct (users/tokens/audit). Tx: per-op UoW. Duplicates: idempotent register-confirm (token single-use). Concurrency: refresh rotation race fails closed (tested). Failures: problem+json, no oracles. Completion without bypasses: yes.

## Org onboarding/membership/clinics
Startable: yes (memberless create, invite flows, clinic CRUD UI). Verified end-to-end incl. blind-404 cross-tenant, ceiling enforcement, `TokenVersion` revocation, roster match. Duplicate invite → 409; double accept → rejected; removed never reactivates. Complete without DB edits: yes.

## Case lifecycle
Startable via portal wizard + staff intake. Endpoint→service mapping verified for all 14 transitions. Validation: patientRef/tooth/shade/material/qty rules server-side. Perms: `cases.*`/`orders.approve`/`cases.assign`. Tenant+clinic checks on every read/write (blind 404). State transitions valid (terminal guards; invalid → 409/422 tested). Persistence: cases/lines/revisions/events/notes + audit. Tx per op via UoW. Duplicates: warnings, not blocks (by design). Concurrency: case-number race retried once. Failures: field errors; recovery via revise/cancel paths. Portal orders land as real Draft cases (verified).

## Production/tasks
Startable from Queue/Production/Case detail. All transitions verified incl. start-requires-assignee, block/complete note requirements, cancel terminal rules, bulk per-record perms with partial-failure-as-data. Unauthorized: 403/404 tested. Suspended org: 403 on writes, reads preserved (Batch 52+57 regression tests re-run green). Concurrent start: exactly-one-wins tested.

## QC/rework/design
Fail-requires-reason; append-only inspections; rework idempotent per inspection; approvals bind exact asset versions; pins explicit; revisions terminal. Cross-tenant/cross-case asset misuse → 404 (tested). Complete without bypasses: yes.

## Procurement/inventory
Request/order lifecycle with approve gates; match-receipt never double-counts (idempotent guard + UQ) and never posts stock; reservations Active→Consumed/Released with lot trace; direct consume guarded. 500-line/200-row caps with truncation flags (disclosed, not silent).

## Files/assets
Upload→sniff→hash→version-chain→attach→download verified incl. spoof/traversal/cross-org/oversize negatives. Measurements server-recomputed. Studio is viewer + points (no server mesh — verified absent, documented).

## Support desk
Full lifecycle verified incl. terminal guards, clinic-linked delivery follow-ups, blind-404 isolation.

## AI advisory
Read-only endpoints verified (ai.read gating, minimized context, validator-clean output); automation-advice always advisory. No mutation path exists (verified: no write calls in copilot code paths).

## Jobs/outbox
Enqueue→claim→execute→retry→dead-letter verified; relay unknown-type→dead-letter; audit exactly-once. Tenant preserved via explicit `TenantId` (verified in code + tests).

## Finance (A/R)
Quote→issue→pay (idempotent, race-tested)→credit/refund→statement/forecast→PDF. No invented billing: subscription/entitlement tables absent (verified).

## Outcome
All 17 workflows verified complete end-to-end against current source. No workflow requires a bypass, manual DB edit, or undocumented step. No invented capabilities claimed.
