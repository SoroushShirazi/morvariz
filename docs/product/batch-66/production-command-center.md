# Production Command Center (6 Items, `Production.tsx` + `Queue.tsx` Detector Reuse)

Pre-existing foundation (reused, not rebuilt): board/mine/deadlines/workload tabs, bottleneck cards with queue deep-links, per-tech workload from real assignments, assign controls with error slots.

1. Board start quick-action (`BoardView` + `BoardColumn`): assigned Open cards get a Start button (`t.taskStart`) via new `onStart` (mirrors the existing `onAssign` pattern: same slot, `col.refresh()` on success AND on 409 — a conflict refreshes instead of showing false success, with the message in the shared `ErrorBox`). Block/complete stay on the case workspace (they require notes).
2. Column view-all links: when `total > items.length` (cap 25), a `t.viewAll · total` link to the status-filtered queue (`queue?view=tasks&taskStatus=`). Documents the cap in place instead of silently truncating.
3. Upcoming case numbers (`DeadlinesView`): new open-cases query (same 200-window the board uses) mapped into `TaskRow` via a new optional `caseNumber` prop — previously title-only rows across different cases were indistinguishable.
4. Mine overdue pills: `MineView` adds the G05 detector query (`/orgs/{orgId}/exceptions`, `overdue-cases` kind) and passes `overdue` into `TaskRow` (new optional prop rendering `t.overdue` err pill). Same server-rule principle as Cases/Queue — no client date math.
5. Bucket view-all links (`DeadlinesView.bucket`): new optional `to` + Section `action` (`queue?due=overdue|today|week`).
6. Unassigned view-all link (workload section, `queue?view=tasks&assignedTo=unassigned&taskStatus=Open`).

No new strings (all keys pre-existed: `taskStart`, `viewAll`, `overdue`, `dueToday`, `dueWeek`). No backend changes.
