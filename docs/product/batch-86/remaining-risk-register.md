# Batch86 — Remaining Risk Register

| # | Risk | Severity | Status |
|---|---|---|---|
| R1 | One transient full-suite failure (478/479) not reproduced on two reruns (479/479) — unidentified flake | P2 | Recorded; needs a named capture if it recurs (run with trx logging) |
| R2 | Package listing requires explicit case id (no org-wide export view) — large-org discoverability | P3 | Paginated case-scoped by design; global view needs a human decision |
| R3 | Retry is same-row re-execution; no cross-job reconciliation workflow for `Unknown` outcomes | P3 | `Unknown` unreachable today; reconcile-manually rule documented |
| R4 | Config whitelist is closed (`label/notes/profile/defaultUnits`) — future connectors may need keys | P2 | Whitelist lives in one tested static; extend deliberately |
| R5 | FA/AR/DE copy unreviewed (one DE typo fixed: "aufzulisten"); EN verified only | P3 | EN mocked + real |
| R6 | No physical-device pass possible (no hardware) | P3 | External dependency |
| R7 | R-shell exit-animation stall (Batch81 R1, pre-existing) | P2 | Untouched |
| R8 | `webhooks.manage` remains dead by design — future callback needs will need a new security review | P3 | Documented refusal, not an oversight |
