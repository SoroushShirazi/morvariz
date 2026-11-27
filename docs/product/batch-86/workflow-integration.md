# Batch86 — Workflow Integration (traceability without auto-advance)

Prescription → case → handoff (exact asset version + prescription
revision) → export package (manifest pins all three + connector
identity) → validation on import (case-linked, integrity-checked) →
production (existing tasks/operations) → QC (existing inspections).
Every arrow is a persisted id; nothing advances automatically —
transitions stay in the existing authorized workflows (accept,
approve, handoff, task completion), which integration rows reference
but never trigger.

The Integration Center links packages to cases and jobs to
connectors; case packages list per case. What was deliberately not
added: automatic task creation from imports, status changes from
job outcomes, or any callback-driven transition (no ingress exists).
