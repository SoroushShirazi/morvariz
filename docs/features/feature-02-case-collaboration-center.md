# Feature 02 — Case Collaboration Center

**Status:** `COMPLETE` (acceptance gate passed 2026-12-18)
**Module:** 02 of 20 — Case Collaboration Center
**Migration:** `20261217195419_M140_CaseCollaborationCenter`
**Schema:** `collab`
**Routes:** staff `/api/v1/orgs/{orgId}/cases/{caseId}/collaboration/*` and
clinic `/api/v1/portal/cases/{caseId}/collaboration/*`

## 1. Discovery summary

Module 01 (Clinic Portal) was verified complete at `dd6ccd39` with its complete
implementation report. Discovery for Module 02 found these existing reusable
capabilities rather than building parallel infrastructure:

- **Membership / authorization:** `MembershipContext` (fresh membership,
  token-version and portal-scope recheck middleware), `DentistPortalScope`,
  `CustomerAccountPolicy`, `PermissionCatalog` (existing `messages.internal`,
  `messages.customer`, `portal.communicate`, `portal.read`, `portal.orders.create`,
  `assets.*`).
- **Case relationships:** `ICaseStore`, `Case.ClinicId`, `CaseNumber`.
- **Files:** `DigitalAssetService` (`UploadAsync`, `UploadPortalAsync`,
  `DownloadAsync`, `DownloadPortalAsync`), `ICaseAssetLinkStore`
  (`PortalVisible` explicit share), `LocalFileStore` allowlist + magic-byte
  sniffing (PDF/PNG/JPEG/STL/OBJ/PLY and other approved formats).
- **Notifications:** `NotificationService` (idempotent dedupe keys),
  `NotificationEvents.Collaboration`, portal `PortalNotificationPreferences`
  (M139) and `PortalUpdates` inbox.
- **Realtime:** `CaseTrackingBroker` in-process targeted hint broker + existing
  fetch-based SSE client pattern (`useCaseTrackingStream`).
- **Audit:** `IAuditWriter` same-unit-of-work outbox pipeline.
- **Existing case communication:** `CaseNote` (legacy notes), `PortalService`
  portal notes, `PortalCollaboration` review sessions/approvals/tickets,
  `SupportDesk`, `ReviewService`. These remain intact and are reused as
  complementary specialized surfaces; Module 02 adds the dedicated structured
  conversation/message domain instead of overloading review comments or notes.

**Real gaps addressed:** no case-scoped conversation domain with immutable
`Internal` vs `ClinicVisible` audience; no participants/read cursor/mute;
no threaded replies, mentions, edit revisions, withdrawal, idempotent sends;
no message attachments linked to the existing asset system; no clinic/lab
conversation APIs; no realtime collaboration channel for both surfaces; no
collaboration notifications/preferences integration; no mobile-first
collaboration UI or localized copy; no dedicated security tests for these
boundaries.

## 2. Domain model and database

All new tables live in schema `collab`; FKs stay inside the schema. Cross-domain
references (`OrgId`, `CaseId`, `ClinicId`, `AssetId`, user ids) are validated in
the application service (ADR-0008 no cross-schema FKs). Fail-closed tenant
query filters were added in `OperationsDbContext` for every new row type.

| Table | Key / indexes | Notes |
|---|---|---|
| `collab.Conversations` | PK `ConversationId`; `IX_CollabConversation_Org_Case_Vis_Status`; `IX_CollabConversation_Org_Case_LastMessage` | `Title`, `Category`, immutable `VisibilityScope`, `Status`(Open/Archived), `CreatedBySide`, `LastMessageAtUtc`, `RowVersion` |
| `collab.ConversationParticipants` | PK (`ConversationId`,`MembershipId`); `IX_CollabParticipant_Org_Member_Status` | `Side`, `Role`(Owner/Member), `Status`(Active/Removed), `Muted`, `LastReadSequence`, `LastReadAtUtc` |
| `collab.Messages` | PK `MessageId`; unique (`ConversationId`,`Sequence`); unique filtered (`ConversationId`,`AuthorMembershipId`,`ClientMessageId`) WHERE not null; time indexes | `Sequence` from DB sequence, `VisibilityScope` immutable copy, `Status`(Published/Withdrawn), `Body` nvarchar(4000), `ContentType` text, reply self-FK (Restrict), `RowVersion` |
| `collab.MessageRevisions` | PK `RevisionId`; unique (`MessageId`,`RevisionNumber`) | prior body, editor, timestamp; append-only |
| `collab.MessageAttachments` | PK `AttachmentId`; `IX_CollabAttachment_Message`; `IX_CollabAttachment_Org_Asset` | references existing `DigitalAsset` + snapshot metadata/version; no file bytes duplicated |
| `collab.MessageMentions` | PK `MentionId`; unique (`MessageId`,`MentionedMembershipId`); `IX_CollabMention_Org_Member` | resolved authorized mention target (membership/user/side) |
| `collab.MessageSequence` | sequence | global monotonic ordering allocated via raw connection command (`NEXT VALUE FOR` cannot be wrapped in a SQL subquery) |

**Concurrency / ordering:** message ordering uses the DB sequence (safe under
parallel sends). Activity timestamps update via atomic `ExecuteUpdateAsync`
(`TouchConversationAsync`) so simultaneous messages from different or repeated
clients do not collide on the conversation `RowVersion`. Client-supplied
`clientMessageId` (max 64) is unique per conversation+author and returns the
original message on replay. Unique violations on concurrent duplicate sends are
mapped to existing-message replay when found or a 409 conflict; message bodies,
edits and feels get standard optimistic concurrency.

**Editing / withdrawal policy:** authors may edit a Published message within
15 minutes; every edit appends a revision and never silently rewrites history.
Any published message may be withdrawn by its author (soft status with marker,
body removed from API projections; audits/history preserved). Withdrawn messages
cannot be edited/replied to; attachments become unavailable. Titles and
visibility are immutable after creation; a clinic-visible copy must be a new
conversation, never a visibility toggle on internal content.

**Migration rollback:** `Down` removes the six tables and the sequence after
dropping child tables; no existing Module 01 table or row is modified.

## 3. API contract

All routes are authenticated (`RequireAuthorization`) and additionally enforce
server-side actor/case/clinic/participant checks inside `CollaborationService`.
Read routes use `perm:cases.read` (staff) / `perm:portal.read` (clinic); writes
additionally require visibility permissions (`messages.internal`,
`messages.customer`, `portal.communicate`) and active/writable organization /
portal account state. Validation errors return `422`; unauthorized/forbidden
conditions are `401`/`403`; cross-tenant, cross-clinic, cross-case and
non-participant access is a blind `404`.

Shared endpoint shape (same relative routes under both prefixes):

| Method | Route (relative) | Request / Query | Response / behavior |
|---|---|---|---|
| GET | `/conversations` | `search`, `category`, `visibility`, `includeArchived`, `onlyArchived`, `page`, `pageSize` | `CollabConversationPage`; clinic never sees Internal; staff Internal list requires active participation |
| POST | `/conversations` | `{ title, category, visibility, participantMembershipIds? }` | `201 CollabConversationDetails`; validates title 3–200, category, visibility, eligible participants; clinic creating Internal → 403 |
| GET | `/conversations/{id}` | — | details + participants/permissions; route `caseId` must match conversation case |
| POST | `/conversations/{id}/archive` / `restore` | — | archive/restore (creator or staff with visibility permission); archived blocks writes with 409 |
| GET | `/conversations/{id}/messages` | `afterSequence?`, `beforeSequence?`, `take<=100` | ascending page, `hasMoreOlder`, `hasMoreNewer`, `maxSequence` |
| POST | `/conversations/{id}/messages` | `{ body, parentMessageId?, clientMessageId?, attachmentAssetIds?, mentionMembershipIds? }` | `201 CollabMessageView`; validation, idempotent replay, mentions, assets, reply root normalization, notifications |
| GET | `/conversations/{id}/messages/{mid}` | — | message view |
| PATCH | `/conversations/{id}/messages/{mid}` | `{ body }` | author-only edit within window; revision history; non-author 403; expired/withdrawn 409 |
| DELETE | `/conversations/{id}/messages/{mid}` | — | author-only soft withdraw (idempotent) |
| GET | `/conversations/{id}/messages/{mid}/revisions` | — | revision views (staff names / clinic only side) |
| DELETE | `/conversations/{id}/messages/{mid}/attachments/{aid}` | — | author-only within edit window; removes link only |
| GET | `/conversations/{id}/messages/{mid}/attachments/{aid}/download` | — | revalidates conversation, message status, case link and asset; clinic uses `DownloadPortalAsync` (shared links only), staff uses `DownloadAsync` (`assets.download`); streamed private bytes |
| GET | `/conversations/{id}/mention-candidates` | `q` | max 20 eligible candidates; clinic suggestions contain only clinic colleagues (no staff identity directory) |
| POST | `/conversations/{id}/participants` | `{ membershipId }` | internal conversation only; owner/creator adds eligible lab member (`cases.read`+`messages.internal`) |
| DELETE | `/conversations/{id}/participants/{membershipId}` | — | internal only; owner removes others, member may leave; owner cannot be removed |
| POST | `/conversations/{id}/read` | `{ lastReadSequence }` | monotonic cursor clamped to max sequence; creates participant row for clinic-visible if absent |
| POST | `/conversations/{id}/mute` | `{ muted }` | per-membership preference |
| GET | `/search` | `q`, `category`, `fromUtc`, `toUtc`, `hasAttachment`, `page`, `pageSize<=50` | authorized message search across accessible conversations; internal/participant/visibility filters applied in SQL |
| GET | `/stream` | — | SSE (`text/event-stream`) opaque `collaboration` hints + heartbeat + `access-revoked`; subscription authorized at connect and revalidated on every signal/heartbeat |
| GET | `/eligible-participants` | lab-only `visibility`, `q` | eligible lab/clinic candidates for conversation creation (max 20, no emails) |

**Representative status/error behavior:** invalid body (>4000, empty, control
characters), unknown category/visibility, ineligible mention/participant or
unshared attachment in a clinic-visible message → 422; non-author edit/withdraw
→ 403; archived conversation write/reply to withdrawn/expired edit → 409;
clinic access to an internal conversation ID → 404; missing/foreign IDs → 404;
unauthenticated → 401.

## 4. Security controls

- **Internal vs clinic-visible isolation is server-enforced:** Internal
  conversations are visible only to active lab participants with
  `cases.read`+`messages.internal`; clinic routes return 404 for internal IDs on
  detail/messages/replies/mentions/revisions/downloads. Clinic listing/search
  only requests `ClinicVisible`. Visibility cannot be changed; a forged
  `visibility` field in a message request is ignored (DTO has no such field) and
  message visibility equals conversation visibility.
- **Actor revalidation per call:** active membership status/token version, org
  active state (portal), portal scope matches route case clinic, customer
  account read/write gate, `CustomerAccountPolicy.AllowsPortalRead/Write`.
  Suspended/removed participants lose access immediately; current tokens fail
  authorization after suspension.
- **Cross-scope IDOR/BOLA:** route `caseId` must equal conversation case;
  conversation case/clinic must match actor; attachment must belong to the
  message/conversation; asset must be case-linked; clinic download re-verifies
  `PortalVisible`; lab download requires `assets.download`. Foreign tenant ids
  are filtered by `OrgId` before lookups and route `orgId` must equal token org.
- **Mentions:** resolved against authorized audience only (Internal = active
  lab participants; clinic-visible lab actor = eligible lab+clinic audience;
  clinic actor = same-clinic portal colleagues only). Forged/unknown mentions
  receive the same validation message. Clinic mention suggestions never expose
  lab staff identities (consistent with portal staff-identity redaction).
- **XSS / injection:** message bodies are plain text (newlines/tabs allowed,
  other control chars rejected); stored verbatim as JSON text and rendered in
  React text nodes with wrapping—no HTML rendering or HTML email generation.
  File names/content types come from the hardened existing upload pipeline.
- **Notifications:** recipients are authorized audience members only; portal
  recipients additionally honor `PortalNotificationPreferences.Collaboration`;
  muted conversations suppress general notifications, mentions override mute;
  removed participants stop receiving notifications; dedupe keys prevent
  duplicate rows; notification failure is caught after message persistence.
- **Realtime:** hints are opaque (kind/time/sequence only) and targeted to
  authorized membership ids (`PublishToRecipients`); internal publishes never
  target clinic memberships; subscription revalidates access on connect, every
  signal and heartbeat, emitting `access-revoked` and closing.
- **Audit:** `collab.conversation-created/archived/restored`,
  `collab.participant-added/removed`, `collab.message-posted/edited/withdrawn`,
  `collab.attachment-removed` are written through the same-UoW outbox with
  non-content detail (no message bodies; verified in test).
- **No duplicate infra:** files use existing `DigitalAsset`/`IFileStore`;
  notifications use `NotificationService`; realtime uses existing
  `CaseTrackingBroker`; audit uses `IAuditWriter`.

## 5. Notifications, realtime and preferences

- New event types in `NotificationEvents.Collaboration`:
  `collab-message`, `collab-reply`, `collab-mention`. Category `case`;
  resource `collab-conversation` + conversation id; `CaseId` enables existing
  case navigation. Frontend notification copy and portal updates labels added in
  all five locales; `CaseTrackingService.IsCollaborationVisibleAsync` rechecks
  that the conversation is clinic-visible and matches the portal clinic.
- Delivery: message + audit persist first; notification rows are created
  afterwards in a guarded block so notification failure never rolls back a
  message. Message send dedupe: `{event}:collab-message:{messageId}:{userId}`.
- Portal user preferences (`Collaboration` flag) apply to all collaboration
  notification events; conversation mute is persisted per membership and
  mention notifications override mute.
- Realtime: existing in-process `CaseTrackingBroker` targeted delivery reused;
  the staff and portal SSE endpoints share case-scoped subscriptions with
  opaque hints. The UI reconnects with bounded backoff and polls every 12s while
  offline; REST snapshots remain authoritative.

## 6. Frontend implementation

- **Shared panel** `frontend/src/pages/CaseCollaborationCenter.tsx`:
  - Two-column desktop layout, single-column mobile flow (list -> thread with
    explicit back navigation; no compressed three-column desktop squeeze).
  - Conversation list search (debounced title/message/file), category,
    status (open/archived/all), audience filter (lab), unread badges, muted and
    archived pills, last preview/time/message count; visibility pills use
    icon + text (never color alone).
  - New conversation form with audience radio choices and explanatory warnings
    (clinic never offered Internal), eligible initial participant multi-select
    (lab), optional for clinic-visible, auto owner participation.
  - Thread: unmistakable visibility banner + per-message Internal pill,
    date separators, sender labels (lab viewer resolves names; clinic viewer
    sees only You/Clinic/Laboratory), timestamps, edited marker, replies with
    parent quote, mentions chips, attachments, loading/empty/error/retry states.
  - Composer: audience reminder bar before sending, reply preview, mention
    picker triggered by `@` with keyboard (`ArrowUp/Down/Enter/Tab/Escape`) and
    touch selection, attachment upload through existing lab/portal file
    endpoints (lab auto-shares uploaded file for clinic-visible conversations
    when `assets.share` is held; otherwise explains failure), busy states,
    `clientMessageId` stable across retries with input preserved on failure,
    no fake progress percentage.
  - Message actions: author edit within window, revision history, withdraw with
    accessible confirmation dialog, attachment preview/download/unavailable
    state, attachment link removal confirmation, archive/restore, mute toggle,
    participants panel.
  - Accessibility: semantic sections/headings, labels + `aria-label` on inputs,
    `role="log"` timeline, live regions for new messages, focus retention on
    composer/mention insertion, 44px touch targets, `dir="auto"` user content,
    reduced-motion-safe animations, visible focus via design tokens.
  - `frontend/src/components/collaborationUi.ts` pure helpers (merge/dedupe,
    mention trigger/insertion, labels, size formatting, disposition parsing,
    previewability) with vitest coverage.
  - `frontend/src/components/useCollaborationStream.ts` fetch-based SSE hook
    with authorization header, opaque hint handling, bounded reconnect.
- **Case 360 integration:** new `#case-collaboration` section on lab
  `CaseDetail` + navigation rail entry gated on `messages.internal` ||
  `messages.customer`; visible to owner (owner bypass) and appropriately
  permissioned roles.
- **Clinic portal integration:** new `#portal-case-collaboration` section on the
  portal case page before the existing collaboration workspace; write/upload
  gates use `portal.communicate`/`portal.orders.create` + account write state;
  read-only roles see threads without composer.
- **Notifications UI:** `notifications.ts` copy + actionable mention/reply;
  `PortalUpdates` labels for new events; `eventLabels.ts` localized `collab.*`
  audit labels in fa/en/ar/de/ru.
- **Localization:** `collaborationCenterStrings.ts` 126 keys × 5 locales
  (`fa`, `en`, `ar`, `de`, `ru`) merged into the base dictionary; satellite
  parity test + placeholder alignment test; i18n gate reports 0 problems.

## 7. Verification evidence (executed)

- **Backend unit:** `dotnet test tests/DentalLab.UnitTests` → **868/868 passed**
  (incl. new `CollaborationPolicyTests` 7 pure policy tests).
- **Backend integration targeted (real API host + SQL Server test DB):**
  59/59 passed across `CaseCollaborationTests` (9), `PortalAccountTests`,
  `DentistPortalScopeTests`, `DentistPortalTests`, `PortalCollaborationTests`,
  `PortalPrescriptionTests`, `NotificationCenterTests`, `EfMigrationTests`.
  `CaseCollaborationTests` covers: internal participant gating/clinic blind 404;
  clinic+lab flow/archive/read-only/cross-clinic+cross-tenant isolation;
  threads/edits/revisions/withdraw/edit-window/mentions/validation/XSS inert;
  attachment share rules/download authorization/deleted asset metadata/remove;
  sequential+parallel idempotency, concurrent sends and message pagination;
  notifications/preferences/mute/mention override/participant removal/suspended
  token; search filters and clinic/internal isolation; realtime SSE targeting &
  anonymous/foreign-clinic rejection; audit outbox content redaction.
- **Authorization matrix:** `AuthorizationMatrixTests` → **10/10 passed**
  (new endpoints present, no duplicate routes/names, auth policies valid,
  anonymous coverage remains exact).
- **Frontend `npm run verify`:** encoding 1932 files clean; i18n 5296 base keys +
  assistant/automation + satellites clean; permissions 148 scopes labelled ×5;
  TypeScript clean; **460/460 unit tests passed (35 files)**; production build
  succeeded.
- **Live browser (real dev API `127.0.0.1:5199` + Vite `127.0.0.1:5173`,
  Playwright + axe-core):** desktop 1440×900 and mobile 390×844, 5 locales
  (`fa/ar/en/de/ru`), both lab Case 360 and clinic portal case page; list +
  thread states (22 audit runs): **0 axe violations, 0 horizontal overflow
  (document + section), 0 interactive targets under 44×44**, correct RTL/LTR.
  Functional live flow passed: lab create clinic-visible conversation, upload
  (PNG) + mention picker + send, reply/edit/revisions/withdraw, search filter,
  create internal conversation; portal list shows clinic-visible only, hides
  internal title/body and lab staff username, opens private attachment preview,
  posts reply; **lab received portal reply via SSE without manual refresh**;
  portal search hides internal content; 0 page errors, 0 unexpected 4xx/5xx.

## 8. Remaining boundaries (non-blocking, documented)

1. **Email/push channels:** existing application has no general outbound
   notification email/push provider (only OTP/invite/reset/dev-inbox senders);
   Module 02 delivers localized in-app notifications + SSE. Adding real email
   templates/push would require a provider integration; no fake sender added.
2. **In-process realtime broker:** SSE fan-out uses the existing single-instance
   `CaseTrackingBroker`; multi-instance deployments need a backplane/sticky
   routing. REST snapshots remain authoritative and the UI falls back to polling.
3. **Clinic-visible participant list is automatic:** clinic-visible access
   follows case/clinic authorization (explicit add/remove applies to Internal
   conversations); mute and read cursors are per membership.
4. **Mention privacy boundary:** clinic mention suggestions show only clinic
   colleagues (lab staff identities withheld as in existing portal surfaces);
   clinic messages still notify the lab side.
5. **Upload progress:** existing fetch-based upload exposes no byte-progress
   events; UI shows honest busy states instead of invented percentages.
6. **Plain-text content:** composer is text + newlines by design (no rich-text
   HTML editor; XSS surface avoided). Domain-object linkage is via reply parent
   and immutable asset attachments (validated against the case); no generic
   arbitrary entity link field was added.
7. **Staff permissions:** `messages.internal`/`messages.customer` are granted to
   custom staff roles (owner bypass); the built-in Administrator role
   intentionally keeps its M06 invariant (no case permissions by default).
8. **Rich moderation/retention:** messages are soft-withdrawn; no admin purge UI
   in this module (audit and history remain).

## 9. Acceptance decision

Module 02 — Case Collaboration Center passes the acceptance gate: backend
persistence/validation, immutable visibility boundary, threads/replies/mentions,
read state, edit revisions, soft withdrawal, idempotency/concurrency, secure
file attachments, notification integration, realtime SSE with revalidation,
audit trail, localization, mobile/accessible UI, and security/regression tests
all verified. **Module 03 has not been started.**
