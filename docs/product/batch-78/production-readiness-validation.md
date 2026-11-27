# Batch78 — Production Readiness Validation (Track 5)

The Job Pack readiness section evaluates four explicit rules against live
payloads; each finding carries provenance (which record) and a drill link:

- Pinned approved design exists → ok (vN) / missing (→ approvals anchor).
- All case tasks Completed → ok (n) / partial (done/total → production).
- Active material reservations exist → ok (n) / N/A (no rule requires
  materials for every case — honestly "not applicable", never a blocker).
- Failed inspections exist → warn (→ production) / clean.

Labels are presentation-only; no domain states added; nothing mutates
case/task state. "Universal readiness" (e.g., mandatory reservations) is
NOT invented — missing prerequisites are reported only where a business
rule already requires them (pinned design for manufacturing, completed
prerequisites per the dependency guard).

## Files

- frontend/src/pages/JobPack.tsx (findings array); i18n `jobReadiness*`,
  `jobMissing`, `jobNotApplicable`, `jobReview`, `jobNoFail` (×4).

## Verification

- Mocked: readiness values asserted (v2 pinned, partial tasks,
  materials present, QC clean).
