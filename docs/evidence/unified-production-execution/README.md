# Phase 34 — Unified Production Execution & Resource Orchestration

This folder contains evidence for the implemented Phase 34 slice.

## Delivered

- Read-only cross-domain readiness engine.
- Source-attributed dimensions: production identity, dependencies, scheduling,
  Traveler (missing), materials (production requirements + Inventory facts),
  equipment, operator/qualification, workcell, quality, data integrity.
- Production-owned `ProductionMaterialRequirement` source (M111) with create,
  list and idempotent cancellation; task-level item/quantity/unit/lot policy.
- Material coverage from real Inventory balances, lots, reservations and issued
  material, including shortage and ineligible-lot blocking.
- Preparation and Execution readiness stages.
- Multiple blockers/warnings/unknowns in one result.
- Current published Phase 30 allocation lookup and stale-window warning.
- Phase 32 equipment eligibility and restriction response.
- Quality hold blocking.
- Operator assignment/skill/`tasks.update` checks.
- Workbench queues (my/all/blockers), overview counts and task workspace.
- Workspace schedule, operations, checklist, dependencies, quality holds,
  actual linked material movements and bounded execution timeline.
- Responsive/tablet and Persian RTL UI.
- Nine real screenshots, including material `Covered` and `Shortage`.

## Not delivered

- No execution commands or Traveler (Phase 31 absent).
- No BOM explosion, operation-level requirement, substitution model or automatic
  reservation/issue/consumption command from the workbench.
- No equipment/quality/schedule source-domain commands.
- No event/outbox integration, readiness persistence, durable exception entity or
  process manager.
- No notification dispatch or integrated rework/handoff.
- No performance/concurrency benchmark.

## Evidence documents

- `DISCOVERY.md`, `ARCHITECTURE.md`, `READINESS.md`
- `PHASE29`–`PHASE33-INTEGRATION.md`, `QUALITY-INTEGRATION.md`
- `API.md`, `STATE-MACHINES.md`, `OPERATIONS.md`, `LIMITATIONS.md`
- `TEST-REPORT.md`, `SCREENSHOTS.md`, `FINAL-REPORT.md`, `CONTINUATION.md`
- `screenshots/` — 9 genuine PNGs

## Migration / database

Phase 34 added one isolated schema migration for the production-owned material
requirement source. It was applied only to the isolated test databases.

- Migration `M111_ProductionMaterialRequirements` (`cases.ProductionMaterialRequirements`).
- `DentalLabOs_Test_Mp26`: `M111_ProductionMaterialRequirements`.
- `DentalLabOs_Test_Mp33_E2E`: `M111_ProductionMaterialRequirements`.
- `DentalLabOs_Dev`: `M103_UniqueEmail`, untouched.
- No production access.

## Test summary

- Unit: **435 passed**, 0 failed, 0 skipped.
- Integration: **718 passed**, 0 failed, 0 skipped.
- Architecture: **10 passed**, 0 failed, 0 skipped.
- Frontend typecheck / i18n / build: passed.
- Browser E2E regression: **5 passed** — Phase 34 (2) plus existing Phase 33
  lifecycle (2) and cycle-count (1) journeys after the Phase 34 UI changes.

## Acceptance gates

| Gate | Result | Evidence |
|---|---|---|
| A Dependency verification | **PASS** | Discovery matrix |
| B Architecture | **PASS** | Read-only orchestration; only production-owned requirements are writable; no duplicate state or process manager |
| C Readiness | **PARTIAL** | Material readiness is real; Traveler remains absent, so execution readiness stays Unknown |
| D Scheduling | **PASS** | Current published allocation read and stale warning; no reschedule ownership |
| E Inventory | **PARTIAL** | Real material readiness, lots, reservations and issues read from Phase 33; workbench issue/consumption commands absent |
| F Equipment | **PASS** | Phase 32 eligibility/restriction integration tested |
| G Traveler | **BLOCKED** | Phase 31 absent; execution Unknown |
| H Quality | **PASS** | Holds block; no release path |
| I Frontend | **PARTIAL** | Real queues/workspace/RTL/tablet; source-domain actions not in workbench |
| J Security | **PASS (tested)** | Tenant/org/queue/permission tests; branch check in service |
| K Reliability | **PARTIAL** | Live source reads; no event/outbox/idempotent command path |
| L Testing | **PARTIAL** | 435/718/10/5 pass; no concurrency/load suite |
| M Release safety | **PASS** | M111 applied only to isolated test DBs; dev DB untouched; no commit/push |
| N Evidence | **PASS** | 9 screenshots, exact commands/counts, limitations recorded |

Phase 34 is **not complete** against the full prompt.
