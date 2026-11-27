# Batch87 — Corrective Action Lifecycle (implemented)

`CorrectiveAction` (per investigation): Open → Completed →
Verified → Closed, owned by `capa.manage` throughout. Completion
requires the responsible person or the investigation owner plus a
note (evidence optional but case-linked when present); future-only
due dates (no invented deadlines); verification requires a different
person than the responsible one (segregation of duties, enforced);
closure requires verification. Completion is never presented as
effectiveness — verification is a separate human result, and no
regulatory claim attaches to either.

Preventive action is not implemented as a concept: duplicating CA
rows would fake a distinction no customer workflow requested
(recorded as remaining work, not built).
