# Collaborative 3D Review (MP17) — README

## Scope and reuse

MP17 adds a version-pinned collaborative review room for digital dental assets. It does not
duplicate assets, versions, measurements, mesh findings, comparisons, design revisions, case
notes, approvals, or notifications.

Reused authorities:

- `DigitalAsset` + `SupersedesAssetId` immutable version chain
- exact stored bytes and SHA-256 (`IAssetStore`, `IFileStore`)
- MP14 mesh parsing and analysis (`MeshFormatParser`, `MeshAnalysis`, findings)
- MP15 measurements and unit/provenance records
- MP16 exact-version comparisons
- MP13 restoration design brief/revisions
- case ↔ asset links, case access, organization membership
- existing permission strings, suspended-organization rules, audit writer
- existing Notification Center and outbox-backed audit
- existing `ModelViewport` rendering, raycasting, anchors, and cleanup

New surface:

- `src/DentalLab.Domain/Reviews/CollaborativeReview.cs`
- `src/DentalLab.Application/Reviews/ReviewService.cs`
- `src/DentalLab.Application/Reviews/Ports/IReviewStore.cs`
- `src/DentalLab.Infrastructure/Reviews/ReviewStore.cs`
- `src/DentalLab.Api/Endpoints/ReviewEndpoints.cs`
- migration `M96_CollaborativeReview` (`reviews` schema)
- `frontend/src/pages/ReviewRoom.tsx`
- routes `/org/:orgId/reviews/new` and `/org/:orgId/reviews/:sessionId`

## Domain model

| Concept | Meaning |
|---|---|
| Review session | durable collaboration context pinned to one exact asset/version/SHA |
| Participant | organization member invited to the session; `Invited` / `Joined` / `Removed` |
| Review item | observation/question/concern/measurement/finding/comparison tied to the session |
| Spatial anchor | validated point on the pinned mesh, serialized with exact source identity |
| Comment | append-only thread message; optional one-level parent comment |
| Assignment | append-only assignment history; one active assignment per item |
| Activity | durable session history (created, invited, joined, commented, assigned, status, closed, reopened) |
| Presence connection | ephemeral authenticated heartbeat row per browser mount |

A session does not own a copy of the asset. It stores `AssetId`, `AssetVersion`, `AssetSha256`,
and `AssetFileName` as the immutable review pin.

## Lifecycle

- Session: `Open` → `Closed` → `Open` (reopen). Closing is rejected while any review item is
  `Open` or `InDiscussion`.
- Review item: `Open` ↔ `InDiscussion`; either can move to `Resolved` or `Dismissed`; closed
  items can be reopened. Resolution/dismissal requires a 3–1000 character note. Reopening
  preserves the note and clears the resolved metadata.
- Comments are blocked on resolved/dismissed items until an authorized participant reopens the
  item.
- Assignment changes end the previous assignment and append a new row; history is preserved.

Resolving an item and closing a session are explicitly **not** design approval, production
release, or clinical validation.

## Exact version pinning

- Creation resolves the exact `DigitalAsset` row linked to the case.
- Every session response includes the pinned asset id, version, and SHA-256.
- A newer version is detected through the existing version chain and reported separately.
- The session never switches to “latest”. A new version requires an explicit new review or the
  existing MP16 comparison workflow.
- Old comments/anchors remain attached to the old version.

## Spatial anchors

Anchor payload:

- exact `AssetId`, `AssetVersion`, `Sha256`
- mesh-local `x/y/z`
- optional reported `FaceIndex` and `ObjectName`
- coordinate space `mesh-local`
- measured nearest-surface distance + acceptance tolerance at creation time

Validation:

1. asset/version/SHA must match the session pin;
2. coordinates must be finite and bounded;
3. the server re-opens the stored bytes and re-verifies SHA-256;
4. the server parses the mesh with the MP14 parser;
5. the point must lie within `max(0.01, bbox-diagonal * 0.005)` of the actual triangle
   surface.

Unsupported server formats cannot create spatial anchors. Anchors are never remapped to a new
version and are never moved to the nearest arbitrary point. `FaceIndex` is stored as reported
context only; reconstruction uses the exact source coordinates and version.

Region anchors, automatic annotation transfer, and cross-version anchor remapping are **not**
implemented.

## Collaboration and real-time honesty

Implemented:

- durable sessions, items, comments, assignments, status changes, activity, audit;
- authenticated in-app notifications for invitations, assignments, comments, and closure;
- authenticated, session-authorized presence through **polling**;
- review-event notifications use a neutral actor label rather than the file-specific
  “Uploaded by” label;
- multiple browser tabs per user with separate connection rows;
- a 45-second online window and a 10-second heartbeat;
- sessionStorage reuse of a tab's connection id across reloads;
- stale presence rows pruned after one hour.

Not implemented / not claimed:

- SignalR, WebSocket, or push delivery;
- live cursor or camera sharing;
- presenter mode;
- server-push comment/status updates (durable updates are fetched through normal API refresh);
- cross-instance push coordination.

Presence is real (derived from authenticated heartbeat rows), but it is **not** a real-time
transport. The UI states this explicitly.

## Security and tenancy

- Every operation derives organization ownership from the session and authenticated membership.
- Cross-organization and unknown session ids are blind not-found responses.
- A user must be a session participant (creator is auto-joined) to read/contribute.
- Session creation/invitation/closure uses the existing `design.review` permission; item/comment
  writes require a joined participant and `cases.read`.
- Case/asset access is re-checked through existing stores; participant invitations are limited
  to active members of the same organization.
- Suspended organizations cannot create or modify review data.
- A notification is not an authorization token; opening it re-checks access.
- Session/member/asset/measurement/finding/comparison references use Guid references and are
  re-validated; no cross-schema foreign keys.
- Audit events: session created, participant invited/removed, item created, comment added,
  item assigned, status changed, session closed/reopened.

## Evidence integration

A review item can reference exact existing records:

- **Measurement**: same case, asset, asset version, and source SHA-256.
- **Mesh finding/analysis**: same asset, version, and SHA-256.
- **Comparison**: the session asset/version must be the reference or target of the comparison.

Evidence cards render the authoritative label/detail and link to the existing measurement,
intelligence, or comparison page. Content is not copied into a second evidence store.

## API

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/v1/cases/{caseId}/review-sessions?assetId=` | participant-visible session summaries |
| POST | `/api/v1/cases/{caseId}/review-sessions` | create pinned session |
| GET | `/api/v1/review-sessions/{sessionId}` | session, participants, items, activity, newer version |
| POST | `/api/v1/review-sessions/{sessionId}/join` | invited participant joins |
| POST | `/api/v1/review-sessions/{sessionId}/participants` | invite member |
| DELETE | `/api/v1/review-sessions/{sessionId}/participants/{membershipId}` | remove participant |
| POST | `/api/v1/review-sessions/{sessionId}/items` | create item/anchor/evidence |
| GET | `/api/v1/review-sessions/{sessionId}/items/{itemId}` | thread, assignments, evidence |
| POST | `/api/v1/review-sessions/{sessionId}/items/{itemId}/comments` | comment/reply |
| POST | `/api/v1/review-sessions/{sessionId}/items/{itemId}/assign` | assign/reassign/clear |
| POST | `/api/v1/review-sessions/{sessionId}/items/{itemId}/status` | resolve/dismiss/reopen/discuss |
| POST | `/api/v1/review-sessions/{sessionId}/close` | close (all items closed) |
| POST | `/api/v1/review-sessions/{sessionId}/reopen` | reopen closed session |
| POST | `/api/v1/review-sessions/{sessionId}/presence/heartbeat` | authenticated presence poll |
| POST | `/api/v1/review-sessions/{sessionId}/presence/leave` | leave one connection |

All routes require authentication and service-level authorization. API contracts never expose
storage paths or arbitrary external URLs.

## UI

`ReviewRoomPage` provides:

- session creation with exact asset/version and optional MP13 revision pin;
- participant invitation;
- real mesh viewport with fit, surface picking, open/resolved markers, selected marker, and a
  localized `aria-live` model-loaded status with real triangle/vertex counts;
- review list with status/category/search/filter;
- item inspector with evidence cards, threaded comments/replies, assignment history,
  resolution/reopening, and explicit “not approval” copy;
- participant panel with real polling presence and connection counts;
- version-pinned header, SHA-256, newer-version warning, and comparison link;
- session activity;
- responsive geometry-first layout (canvas first on smaller screens; 3-column at wide desktop);
- Persian RTL and English LTR;
- localized statuses, categories, actions, errors, dates, and notifications.

## Migration and safety

`M96_CollaborativeReview` is additive only: seven tables in the `reviews` schema plus indexes.
It was applied to `DentalLabOs_Test` only. The Development database was not modified.

## Known limitations

1. Durable updates require an API refresh; there is no push/WebSocket transport.
2. Presence is polling-based and may show a connection for up to 45 seconds after a hard
   disconnect.
3. Region anchors and anchor transfer to newer versions are unavailable.
4. One pinned asset per session; multi-asset sessions are not implemented.
5. No camera sharing, cursor sharing, or presenter mode.
6. No comment edit/delete endpoint; discussion history is append-only by design.
7. No branch/merge revision model; MP13 revision linkage is optional and authoritative.
8. Formal approval, quality holds, and production release remain in their existing governed
   workflows; this feature does not perform them.
9. Face index is reported context, not a geometry reconstruction key.
10. Unsupported server formats cannot create spatial anchors.
