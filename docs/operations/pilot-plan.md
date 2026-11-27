# Morvariz — Controlled Pilot Plan (staging rehearsal verified, real users pending)

> Status: **staging rehearsal complete, real-world pilot NOT started.**
> No authorized pilot participants exist yet; no real patient data, no live
> payments, no production deployment. This plan is executable the moment the
> owner authorizes participants. Everything below that claims verification was
> verified on an isolated E2E stack against the current tree (see §8).

## 1. Entry gate (from the Phase-4 assessment: BLOCKED_BY_EXTERNAL_REQUIREMENTS)

The pilot may start when ALL of these are true:

- [ ] Working tree is clean and a release candidate is built with
      `deploy/windows/Build-Release.ps1` (it refuses dirty trees by design).
- [ ] At least one laboratory organization has explicitly authorized participation.
- [ ] Backup/restore drill re-run against the pilot database (scripts exist:
      `deploy/windows/Backup-Database.ps1`, `Restore-Verify.ps1`).
- [ ] Decision recorded for: doctor file-upload permissions (P1 open, §8),
      missing Cancel-case route (P2, service exists, no endpoint), task/case
      priority vocabularies (P2, `Rush` vs `Low/Normal/High/Urgent`).
- [ ] Support channel + incident contacts named (no customer data flows until then).

## 2. Scope (verified subset only)

**In scope:** onboarding (owner creates org, invites roles), doctor portal
ordering (patient → restorations → review → submit; **excluding file upload**),
lab intake (submit/accept), production tasks (assign/start/complete with
notes), QC Pass/Fail + rework loop, inventory receive (lot-tracked, with QC
lot-accept) → reserve → consume, shipments create→ready→handover→deliver,
invoices (issue/pay full/partial, idempotent replay), statements, global
search deep-links, org-structure deep-links.

**Explicitly out of scope:** portal file upload/download (blocked, §8),
case cancellation via UI (no route), 3D Studio beyond basic viewing, PWA
install/update behavior on devices, Windows installer distribution,
BI/reporting depth, bulk imports.

## 3. Roles (least-privilege, as rehearsed)

Owner (all) · Manager (`cases.*`, `orders.approve`, `tasks.*`, `shipping.*`,
`reports.view`, …) · Technician (`cases.read`, `tasks.read/update`, …) ·
QC (`quality.inspect`, …) · Storekeeper (`inventory.*`, `catalog.manage`) ·
Finance (`finance.*`, `crm.read`) · Doctor (clinic-scoped
`portal.read`+`portal.orders.create`). Full matrices live in the rehearsal
driver convention; the backend enforces every boundary (verified 403/404s).

## 4. Stop conditions (pause the pilot, protect data, investigate)

Suspected data loss · unauthorized access or cross-clinic exposure ·
corrupted financial records · incorrect stock balances · core-workflow
breakage · backup integrity failure · unrecoverable app behavior · any
patient-data exposure. Procedure: stop new work → preserve evidence (traces,
DB snapshot, logs) → fix forward or restore from verified backup → add
regression coverage → owner approval before resume.

## 5. Feedback taxonomy (file every item with role/module/steps/evidence)

`CRITICAL_BUG` · `FUNCTIONAL_BUG` · `UX_PROBLEM` · `MISSING_CAPABILITY` ·
`PERFORMANCE_PROBLEM` · `TRAINING_PROBLEM` · `CONFIGURATION_PROBLEM` ·
`PRODUCT_REQUEST`. Do not auto-convert every UX_PROBLEM into code; batch
P2/P3 for design review.

## 6. Success measures (propose; agree with the owner before the pilot)

Onboarding assist-time per role · order submit success rate · intake
accept/reject cycle time · task completion with notes · QC first-pass vs
rework rate · stock reconciliation (must stay exact) · invoice↔statement
reconciliation (must stay exact) · failed/interrupted operations with
evidence · support contacts by category.

## 7. Known limitations at pilot start (verified, not assumed)

1. Portal file upload/download 403s for clinic-scoped doctors (P1).
   Workaround: lab attaches files; doctor tracks without files.
2. No Cancel-case route (P0 service exists, no endpoint).
3. Task vs case priority vocabularies differ; integrators must map.
4. Transient forbidden-wall flash (~2.5s) on fresh deep links; self-resolves,
   no failed requests (P3, shell-owned area).
5. Singular/plural copy (`1 results`) pinned by existing specs (P3).
