# Batch87 — Traceability Investigation (recall-style, without recall claims)

The lot/equipment impact endpoints answer "which actual records are
linked to this source?" over persisted rows only. This is an
internal investigative report, explicitly not a certified recall
system: it cannot notify clinics, withdraw products, block shipments
(except the single export hold gate), or message regulators — no such
code paths exist, and the UI states the limits alongside results.

Starting points supported: material batch (lot), equipment instance
(+ window), and by composition any case, unit, job, revision, or
operation reachable from genealogy. Unknown outcomes reconcile
manually; the system never auto-escalates an investigation into
customer-facing action.
