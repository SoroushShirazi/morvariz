# Pilot Operator Quickstart (staging-verified 2026-11-16)

Every flow below was executed end-to-end on the isolated stack (UI + API +
fresh DB reads). Replace `ORG` with the pilot organization id.

## Owner (first run)

1. Register at `/register`, confirm via dev-inbox (Development only),
   log in, create the organization (`/orgs/new`).
2. Create roles (`/org/:orgId/roles` → set permissions per pilot-plan §3),
   invite members with the matching clinic for doctors.
3. Verify backup: `deploy/windows/Backup-Database.ps1 -Database <Db>` then
   `Restore-Verify.ps1` (see `docs/operations/backup-restore.md`).

## Doctor (clinic-scoped portal)

1. Accept the invitation, log in → lands in `/portal`.
2. New order wizard: Patient & schedule → Restorations (catalog item, FDI
   tooth e.g. `11`, shade e.g. `A2`) → Files (**currently blocked — skip**,
   §7.1) → Review & submit → **write down the C-2026- number shown**.
3. Track under `/portal/cases`; use order notes for clarifications.

## Intake / Manager

1. `/org/ORG/cases` → open the submitted case → Submit (if Draft) → Accept
   (needs `orders.approve`; missing it 403s by design).
2. Create production tasks on the case, assign to technicians.
3. After QC Pass on all work: complete the case, then ship:
   create → ready → handover (`CourierManual`/`HandDelivery`/`Pickup` only)
   → deliver. Skipped QC or incomplete case work blocks delivery by design.

## Technician

1. `/org/ORG/work` (or Queue) → open assigned task → Start (requires
   assignment first — 409 otherwise, by design).
2. Add progress notes via task comments; declare material needs.
3. Complete with a real completion note (required, ≥1 char).

## QC

1. Inspections on completed tasks: Pass (with reason) or Fail (reason
   required) → failed work never reads as approved (`N/A`, never green).
2. Rework is created by a coordinator (`tasks.create` required — QC alone
   gets 403 by design); re-inspect after completion.

## Storekeeper

1. Receive with lot + opKey (`POST inventory/receipts`; replays with the
   same `opKey` answer `200` + the original movement — never double-post).
2. Lot-tracked items: QC must accept the lot first (auto-accepted only when
   the item needs no inspection).
3. Reserve with the lot name → consume from the reservation; verify
   onHand/reserved/available in balances after every step.

## Finance

1. Invoice per case → Issue → record payment (full or partial).
   Retrying with the same `IdempotencyKey` returns the original payment
   (`200`), never a duplicate.
2. Reconcile against the clinic statement; totals must match exactly.

## When something looks wrong

1. Screenshot + URL + role + time; check `/api/v1/info` and `/health/ready`.
2. If the app is down: the vite proxy answers `503 problem+json`
   (`dependency-unavailable`) — start/verify the API, then reload.
3. Never reseed, reset, or restore over shared databases; use the isolated
   E2E procedures (`frontend/e2e/helpers.ts` header documents the exact
   commands) and the `Restore-Verify.ps1` guard (refuses existing names).
