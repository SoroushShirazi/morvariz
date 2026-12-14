# Laboratory User Guide (Release Candidate `bacb410`)

1. Case intake: Cases → New (clinic, lines with tooth/shade/material/qty) → Submit → Accept (needs `orders.approve`). Post-accept edits go through Revisions (history is immutable).
2. Task assignment: Queue → assign to an active member (skill-gated where required) → Start (needs assignee) → Block (reason) / Complete (note) / Cancel. Saved views store your filters (20 max, private).
3. Digital assets: Files → Upload (PNG/JPEG/PDF/ZIP/TXT/STL/OBJ/PLY/GLB, ≤200MB; content is verified, spoofed files are rejected) → attach to the case. New versions link to the old one; nothing auto-attaches.
4. Design workflow: Studio measurements are explicit points with an explicit mm-or-unit assertion. Threads + revision requests reference exact asset versions; approvals pin one exact version.
5. Collaboration: case notes + task comments are append-only; replies reference the original note.
6. Manufacturing: Equipment → register/status; Shipments → ready → handover → deliver/fail/return. Statuses are manual records, not live telemetry.
7. QC: record Pass, or Fail with a mandatory reason. A fail can spawn exactly one rework task (idempotent). History is never edited.
8. Rework/Delivery: complete rework like any task; deliver via shipment; the clinic sees only its own cases.
