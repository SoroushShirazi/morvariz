# Support Desk Improvements (`frontend/src/pages/Desk.tsx`, no backend changes)

The ticket model already carries everything needed (`TicketDetails`: description, statusNote,
owner, due/created/first-response/resolved/closed timestamps, overdue flag); the queue page
simply was not showing or acting on it. Five genuine improvements, all on real server data:

1. **Workload dashboard**: Open / In-Progress / Waiting / Unassigned counts via cheap
   `pageSize=1` totals (Batch61 HomePage pattern, no new endpoints), each deep-linking to the
   matching filtered queue (`?status=Open`, `?status=Open&owner=unassigned`, …).
2. **Richer rows**: description line (when present), created date, response duration
   (`firstResponse − created`, `durationMinute/Hour/Day`) and resolution duration
   (`resolved|closed − firstResponse|created`) computed client-side from server timestamps —
   measured facts, no invented metrics.
3. **Quick-assign with honest 409 handling**: per-row owner select (roster-gated, `Owner: {title}`
   accessible label); success and conflict both refresh the queue, and any failure surfaces in
   the dashboard-level error slot instead of silent retry.
4. **Assignment visibility**: owner names roster-resolved with the established
   `Assigned`/`Unassigned` fallbacks (unknown membership ids show `Assigned`, never a raw GUID).
5. **Status notes surfaced**: `statusNote` renders inline in the row when present.

## Acceptance notes
- No state machine touched; no new endpoints; permission checks unchanged (`support.manage`).
- Comment/rich-text experience: out of scope — the ticket model exposes no comments thread on
  this surface; nothing was invented.
- Ticket attachments: no separate attachment store exists; the asset system remains the single
  store (linkage is via the related case). Not duplicated.
