# Batch83 — Case Activity Timeline

No new stream. Sources, in order of authority:

1. **Persisted business events** — `CaseEvent` rows (`GET .../events`):
   created/submitted/accepted/rejected/cancelled/completed/assigned,
   lines, revisions, task/inspection/rework/handoff/measurement/review
   transitions. Actor = `ActorMembershipId` (resolved via roster where
   available; never invented).
2. **Persisted audit rows** — queryable separately (`/orgs/{id}/audit`
   by resourceId); not merged into the timeline (different grain).
3. **Entity-state snapshots** — section lists (tasks, handoffs) show
   *current* state with timestamps; labeled as state, never as events.
4. **Derived entries** — none. The overview stage/blockers are computed
   live and shown in the overview section, not injected into history.

Ordering: `CreatedAtUtc` ascending per feed (established). Timestamp
semantics: event time = recorded time; completion time = transition
time (`CompletedAtUtc` etc. shown on the record, not backdated into
the feed). No duplicate rendering: one transition = one `CaseEvent`
(the services already centralize history writes).
