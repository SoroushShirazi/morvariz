# Batch83 — Existing Case Lifecycle Map (source-traced)

```
intake        Draft ──submit──► Submitted ──accept──► Accepted ──complete──► Completed
                │                  │  reject            │  revise↺ (revision row)   cancel↘
                │                  ▼                   │                         Cancelled
                │               Rejected (terminal)     ▼
                │                              ┌─ assets (upload/link, version chain, NO auto-attach)
                │                              ├─ reviews (Decision/Approval @version; pin explicit)
                │                              ├─ measurements/notes (Studio, case+asset scoped)
                │                              ├─ HANDOFF vN ──► [task?] (Active/Superseded/Cancelled)
                │                              ├─ tasks (Open→InProgress→Completed; Block/Unblock; Cancel)
                │                              │    └─ checklist, deps, comments, subtasks (1 level)
                │                              ├─ inspections (Pass/Fail, append-only)
                │                              │    └─ Fail ──► rework (idempotent per inspection)
                │                              │                     └─ revised asset ──► new handoff ──► reinspect
                │                              ├─ tickets (case-bound support threads)
                │                              ├─ shipments (one live per case; handover/deliver)
                │                              ├─ invoices (case-bound; payments via invoice)
                │                              ├─ inventory moves/reservations (optional case link)
                │                              └─ events (case.* timeline; audit via resource strings)
```

Independent states, own sources of truth (no master status invented):
Case / Task / Handoff / Inspection / RevisionRequest / Shipment /
Invoice / Ticket. Production readiness today = "case Accepted" (no
approval/handoff gate — preserved, not invented).

Relationships WITHOUT domain data (excluded from overview): procurement
↔ case (none), notifications → case query (none), audit → case (string
refs only), payments → case (via invoice).
