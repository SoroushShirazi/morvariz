# End-to-end workflow map — Morvariz (verified 2026-10-24, code + tests)

Convention: persona → goal → route → real API → states → evidence → gap.
`VERIFIED` = executed test or inspected behavior. No invented steps.

## P1 — Lab owner (org admin, all permissions)

| Journey | Route → API | States covered | Evidence | Gap |
|---|---|---|---|---|
| Intake a case | Cases → POST /orgs/{id}/cases | validation errors name missing fields; draft→submit→accept/revise/complete | cases.spec 16/16, intake wizard E2E | none blocking |
| Track production | Queue/Home attention → tasks API, blockers, due dates | pending/overdue/blocked flags, deep links | dashboard.spec, exceptions.spec | none blocking |
| Review QC + rework | Case detail QC section; fail requires reason; rework preserves history | pass/fail + reason gate + history | production.spec, QC tests | none blocking |
| Approve design | Case approvals; version-pinned approve; revision requests | exact-version binding, no auto-carry | design.spec, approval tests | none blocking |
| Invoice + forecast | Finance forecast (totals/buckets/overdue) + CSV export | collected/outstanding/undated split, drill-down | finance tests, forecast.spec | outflows absent (stated in UI) |
| File lifecycle | Case files: upload sniffed → version chain (supersedes) → authorized download | STL/OBJ/PLY (M10 sniff tests); vN pills; blind cross-org 404 | files.spec, studio.spec, M07/M10 | GLB unsupported (stated) |

## P2 — Technician / designer (cases.read + production perms)

| Journey | Route → API | States covered | Evidence | Gap |
|---|---|---|---|---|
| Inspect case + files | Case detail → attachments → /files/{id}/content (authz) | empty/invalid/unsupported handled | files.spec, studio.spec empty states | none blocking |
| Open Studio on a case | Studio?caseId → case attachments list → authorized download → STL/OBJ/PLY parse | loading/ready/empty/unsupported/failed; case-switch clears all state | studio.spec (both viewports) + M10 | tooth segmentation: NOT segmented (single meshes); no per-tooth selection claimed |
| Measure + persist | Studio measure → POST /cases/{id}/measurements (server recomputes) | pending pair → save → reload → rename/delete; unit stays model-units until asserted | studio.spec, M10StudioTests | no calibration wizard (guidance copy only) |
| Review + revise | Approvals pin, revision requests, version compare note | version-bound decisions | design.spec, RevisionSection | side-by-side visual diff: honest gap (no geometric diff) |

## P3 — QC inspector

Pass/fail + reason + rework loop with history. Evidence: production.spec, inspection tests. No invented thresholds (OQ-S3 open).

## P4 — Dentist / clinic user — MAPPING, not a portal

Domain fact (verified 2026-10-24): Dentist is a CRM record (`Dentists` table, clinic-bound), NOT a login identity. Memberships are org-level permission sets; case reads gate on `cases.read` (CaseService.cs:604+) with NO clinic-scoped restriction — any member with cases.read sees all org cases (clinic is a filter, not a boundary).
Therefore: a clinic reviewer works as an org member with a scoped-down role (support.manage for tickets, cases.read for review, approvals per policy). There is NO clinic login, NO blind cross-clinic enforcement inside an org, NO dentist portal. Status: G06 NOT_STARTED (design doc exists). Do NOT build a fake portal; do NOT claim clinic isolation inside an org.
Relevant tests: clinic isolation + case assignment negatives (cross-ORG blind 404 — enforced); nothing enforces cross-CLINIC blindness by design.

## P5 — Intake / front desk / finance / dispatch

Covered by P1 rows + role permissions. No persona-specific views exist beyond permission gating (roles matrix). No gap beyond documented BLOCKED items (scheduler, carrier API, financial policy).

## Cross-cutting truth table (Studio CAD question — FINAL VERDICT 2026-10-24)

Morvariz Studio is a REVIEW workspace: case-aware loading, real mesh parsing (STL/OBJ/PLY), orbit/zoom/presets, surface measurement with server recomputation, version-bound approvals, case-scoped annotations (measurements). It is NOT CAD: no geometry authoring, no margin-line editing, no insertion axis, no contact/clearance computation, no thickness rules, no tooth library, no manufacturing export beyond source bytes. A genuine CAD engine = separate product class (3Shape Dental System / exocad DentalCAD: indications + articulator + model builder + manufacturing export, licensed seats — verified from official vendor pages 2026-10-24). No such engine, license, or validated algorithm exists in this repo. Render this verdict in product copy (already: faq3A, sc3Body) and never imply otherwise.
