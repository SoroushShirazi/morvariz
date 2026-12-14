# Feature 39 — REALTIME.md

## Transport (reused, not duplicated)

`CaseTrackingBroker` (in-process per-case SSE fan-out) + `GET
/portal/cases/{caseId}/tracking/stream`. No SignalR/WebSocket/new library.
Single-instance by design (documented Feature 37 limitation); REST snapshots
are authoritative, so multi-instance would only delay hints, never corrupt
state.

## Subscription authorization

The stream endpoint revalidates `CaseTrackingService.CanAccessAsync`
(clinic scope + own-case) before subscribing and on every heartbeat/signal
before delivery. Loss of scope mid-stream emits `access-revoked` and stops
the connection. The frontend (`useCaseTrackingStream`) reconnects with
bounded exponential backoff and always refetches REST on any signal.

## Event kinds and targeting

Payloads are opaque hints: `event: tracking`, `data: {kind, atUtc,
sequence}`. Feature 39 publishes kinds `review`, `ticket`, `approval`,
`annotation` through `PublishToRecipients(orgId, caseId, kind,
recipientMembershipIds)`:

- Recipients = joined session participants except the actor (reviews,
  annotations), or the ticket clinic's active portal users (waiting).
- A null/empty recipient list keeps the Feature 37 broadcast behavior.
- Connections without a membership id (legacy) receive only broadcast kinds,
  never targeted collaboration hints.

Every collaboration service publishes **after** the authoritative transaction
commits (same-UoW notification rows + outbox where applicable). A failed
broadcast never rolls back the business record; the next REST refresh is the
recovery path.

## Frontend state handling (`PortalCollaborationSection`)

- One shared `useCaseTrackingStream(caseId, onSignal)` per case page drives
  refresh of sessions, tickets, approvals, files, history and participants.
- Deduplication by stable ids (`sessionId`, `ticketId`, …); SSE never
  appends records directly.
- Unsent composer drafts are local state and are never overwritten by
  incoming signals.
- Connection pill (`Live`/`Connecting`/`Updates paused`) is honest: it
  reflects the actual stream state, and refresh buttons always work offline
  of the socket.
- Multi-tab: each tab holds its own SSE subscription; both reconcile from
  the same REST source, so no duplicate records and consistent read state.

## Verified behavior

- `Portal_Realtime_Delivers_Targeted_Collaboration_Hint`: invited clinic
  stream receives the hint when the lab comments.
- `Realtime_Stream_Delivers_Committed_Change_And_Reauthorizes` (Feature 37,
  still green): committed change → hint → revocation → `access-revoked`.
- Browser E2E reloads the case page and asserts server-persisted state
  (no page-memory reliance), exercising the reconnect-recovery path.
