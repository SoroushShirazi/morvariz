# Feature 39 — IMPLEMENTATION.md (Clinic Collaboration Workspace)

## Scope (exact roadmap identity)

Group 5 — Customer Portal & Clinic Experience, Feature 39 — Clinic
Collaboration Workspace. Eleven canonical components, all implemented and
verified (see FINAL-REPORT.md matrix). Features 40/41 untouched; Features
37/38 ownership preserved (tracking stays the production-status source;
prescription revisions stay Feature 38's domain).

## What existed (verified, not assumed)

- `ReviewSession` engine (MP17): version-pinned sessions, participants,
  items with 3D anchors/evidence, threaded comments, assignments, activity,
  presence — staff-only, no portal surface.
- `CaseNote` message threads, task comments, `DesignRevisionRequest`,
  `DesignApproval` + pin, `SupportTicket` service desk, `DigitalAsset` +
  `CaseAssetLink.PortalVisible`, in-app `Notification` + dedupe, `CaseTrackingBroker` SSE.

## What was implemented

**Backend (all reuse, one bounded table):**
- `ReviewService` portal surface: list/get/join/create session (invitation +
  asset gate), create/get item, post comment/reply, status lifecycle,
  assign, presence heartbeat/leave; clinic-safe projections (no membership
  ids); staff paths now also publish targeted realtime hints and
  resolve/reopen notifications. Content mutations require writable accounts
  (presence stays read-available — ephemeral). Clinic-created sessions
  auto-invite the lab design team so the laboratory can discover and respond
  (staff reads stay invitation-gated — existing rule preserved).
- `SupportDeskService`: portal list/get/create/respond for own-clinic
  tickets; response posts a `CaseNote` Message and resumes to `InProgress`
  (never auto-resolves); `ticket-waiting` clinic fan-out.
- `DesignApprovalService`: portal list/decide on shared/own assets
  (immutable, version-bound, reason required); pin moves stay staff-only.
- `CollaborationAnnotationService` (new) + `CollaborationAnnotation` table
  (`reviews` schema, migration M116): session-scoped 2D image annotations
  with normalized coordinates, Open/Resolved lifecycle, participation +
  asset-visibility gates, targeted hints.
- `PortalService.PostMyNoteAsync`: optional `assetId` attachment (case-linked,
  visible-or-own).
- `PortalCollaborationService` (new, read-only): participants, history
  (session activity + ticket/design events), shared files.
- `NotificationService`: types `ticket-waiting`, `ticket-responded`,
  `review-annotation-added`, `review-annotation-resolved`,
  `collab-file-shared`, `collab-approval-decided`; `Collaboration` set;
  portal inbox = Tracking ∪ Collaboration with per-row visibility rechecks.
- `CaseTrackingBroker.PublishToRecipients` + `ICaseTrackingRealtimePublisher`
  default method (additive; Feature 37 broadcast preserved).
- `PortalCollaborationEndpoints` (25 routes) + validators; staff annotation
  read on `ReviewEndpoints`; DI registrations.

**Frontend:**
- `PortalCollaboration.tsx` (`PortalCollaborationSection`): six tabs
  (discussions/files/requests/annotations/approvals/history), participants
  row, pending-work pills, live connection pill, responsive grid,
  RTL/LTR-safe, keyboard-operable, polite status announcements.
- Image annotation viewer: click-to-pin normalized markers over the
  authorized file blob, percent-positioned overlay (resize-safe) + list
  alternative with author/side/time/version.
- Wired into `PortalCasePage` below the prescription section; shared SSE
  hook refreshes all lists on any hint; drafts are never overwritten.
- `portalCollaborationStrings.ts` (fa/en/ar/de, ~70 keys) registered in
  `strings.ts`; `tsc` + `check-i18n` + `vite build` green.

**Database:** M116 `CollaborationAnnotations` (additive; indexes on
(Org,Session,Time) and (Org,Asset,Version); `RowVersion` concurrency).
M115 backfilled existing case-asset links as portal-visible (prior work).

## Known limitations (documented, not hidden)

- 3D mesh annotation stays staff-side (`ReviewItem.AnchorJson`); the portal
  offers 2D image notes only — no faked 3D anchors.
- Presence heartbeat allowed for read-only accounts (ephemeral, no business
  state); all content mutations require writable accounts.
- SSE is single-instance (Feature 37 limitation); REST is authoritative and
  the UI stays usable when the socket is down.
- No email/SMS/push providers (in-app only); no Feature 40 branding, no
  Feature 41 analytics.
