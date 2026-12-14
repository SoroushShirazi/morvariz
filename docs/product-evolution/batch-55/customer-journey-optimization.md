# Customer Journey Optimization (Evidence: Suites + Code, No Invented Behavior)

Interaction counts below are measured from the API contract (requests per journey), not user behavior.

- Administrator (setup/users/clinics/config/monitoring): org create (1) → invite/accept per member (2–3) → role grant (1) → clinic + roster (2) → verify via lists. Friction: none reproduced. Missing info: no in-app subscription state (documented, not a defect). Recovery: re-invite/revoke paths suite-green.
- Manager (workload/cases/tasks/manufacturing/QC/reporting): dashboard + queue + case detail + ops screens; all reads permission-gated and suite-green. Friction: none reproduced.
- Designer (discovery/loading/comparison/collaboration/handoff/revision): case → linked assets → measurements/threads → revision/pin. Friction: none reproduced (version navigation exact by design).
- Production operator (assigned work/jobs/evidence/failure/rework): queue → start/block/complete with notes; failure = 422 with reason + retry path. Friction: none reproduced.
- QC personnel (pending/inspections/docs/fail/reinspect): pending list → record (fail needs reason) → rework linkage. Friction: none reproduced.
- Clinic user (submit/visibility/approve/revision/tracking): order draft → submit → files → approve/request-revision. Friction: none reproduced.

No journey shows measurable unnecessary steps, missing information, or broken recovery in the current contract. Improvements therefore target FUTURE validation (instrument step counts once real usage exists) rather than redesign. No redesign performed (no evidence warrants it).
