# Batch85 — Controlled Procedure Lifecycle (implemented)

Procedures are `TechDocument`s of type `Procedure` (or
`InspectionProcedure`/`Training`/`MaintenanceInstruction`) with
per-revision numbered steps (`TechDocStep`, 1–100, replace-as-a-set).
The same Draft → InReview → Approved → Released lifecycle applies —
no parallel workflow engine, no second approval system.

- Steps editable only in Draft/InReview; frozen from Approved on.
- Submit optionally records a reviewer (must be an active same-org
  member); approval/release require `knowledge.approve`; verification
  queue surfaces InReview docs to verifiers.
- No auto-promotion: informal notes never become procedures; nothing
  is released without the explicit human transitions above.
- Acknowledgment/training-outcome tracking: NOT built (would be an
  HR-adjacent claim without a customer workflow — recorded as
  remaining work, not faked).
- A procedure approval is an internal workflow event, never a
  regulatory approval — stated in UI-adjacent docs and enforced by
  the absence of any compliance claim in code.
