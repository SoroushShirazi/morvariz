# MASTER BATCH-68 REPORT — Notification Center & Workflow Events

## 1. Reconciliation baseline
- Start: HEAD `bacb410` (detached), 81 dirty entries (pre-existing Batch47–67 stack + docs).
- End: HEAD `bacb410` (unchanged), no commits/pushes, no destructive git operations.
- Batch67 recovery verification (from source, not assumed): `AddAsync(DigitalAsset)` +
  `AddAsync(CaseAssetLink)` both present (`AssetStores.cs` L65/L105); `DownloadedAsset`
  present (`DigitalAssetService.cs` L33); all Batch67 search additions intact. Batch67 docs
  preserved (11 files); no Batch65/66/67 file overwritten — only narrow additive hunks.

## 2. Architecture decision (no second event bus, no new worker)
Outbox exists (transactional writer, at-least-once relay with retry/dead-letter/RowVersion
safety) but carries only audit + jobs — no business-event stream. Notifications persist
directly in the triggering transaction via `NotificationService` (same UoW commit);
idempotency = check-then-insert + unique `(OrgId, DedupeKey)` backstop (mirrors INV-012).

## 3. Enhancements (17 distinct, 6 areas)
**Data/API/services (4)**: `Notification` entity + `notifications` schema + 3 indexes +
`AddNotificationCenter` migration; `INotificationStore`/EF store; `NotificationService`
(allowlist validation, idempotent create, recipient-pinned list/count, gated read transitions);
4 endpoints (`perm:notifications.read`) + role seeding (Administrator/Member; portal ceiling intact).
**Inbox/UI (5)**: shell bell (self-gating 403-hide, unread badge, recent popover, view-all) +
nav entry; full inbox (URL filters, pager, newest-first); read/unread per-row + mark-all;
lazy authorized detail expansion with unavailable fallback; `?open=` bell deep links.
**Workflow integrations (5 areas, 8 policies, 10 emissions)**: case/task(+subtask/reassign,
bulk-safe)/QC-fail(relevant-actor fallback)/rework/review-requested/resolved/rejected/
ticket-assigned/resolved/closed — each with explicit recipient rule; portal/procurement/
noise events deliberately refused with documented reasons.
**Security/idempotency (4)**: recipient/tenant isolation + blind 404s; notification≠grant
(no stored labels, live authorized expansion); suspended-org write gate; stable-key
idempotency (+409-conflict residual posture documented).
**Localization/a11y (3)**: 44 keys ×4 + templates + unknown fallback; RTL proven (fa);
labeled bell/popover/inbox, focus return, no color-only semantics.
**Tests (2 suites, 11 new)**: 7 integration + 4 mocked interaction tests.

## 4. Changed files (this batch; rest is pre-existing stack)
- Backend: `Domain/Notifications/Notification.cs` (new), `Infrastructure/.../NotificationConfigurations.cs` (new),
  `OperationsDbContext.cs` (DbSet + filter), `Migrations/*AddNotificationCenter*` (new),
  `Application/Notifications/` (service + ports, new), `Infrastructure/Notifications/NotificationStore.cs` (new),
  `Api/Endpoints/NotificationEndpoints.cs` (new), `Program.cs` (+1), `DependencyInjection.cs` (+2),
  `OrganizationService.cs` (+notifications.read on 2 role seeds),
  `SupportDeskService.cs` (+helper + 3 policies), `CaseService.cs` (+1 policy),
  `ProductionService.cs` (+helpers + 5 policies), `DesignRevisionService.cs` (+helper + 2 policies, +IMembershipStore).
- Frontend: `notifications.ts` (new), `pages/Notifications.tsx` (new), `components/layout.tsx`
  (bell + nav), `App.tsx` (+route), `i18n/strings.ts` (+44 keys ×4).
- Tests: `IntegrationTests/NotificationCenterTests.cs` (new, 7), `e2e-mock/notifications.spec.ts` (new, 4).
- Docs: `docs/product/batch-68/` (12 files).

## 5. Verification summary
`dotnet test DentalLab.slnx`: unit 77/77, arch 8/8, integration 382/382 (incl. 7 new), 0 failures.
`tsc` 0, `vite build` 0 (+1 pre-existing warning). Mocked browser: 4/4 new, 13/13 full layer.
FA/EN/AR/DE + RTL proven. Tenant/recipient isolation, blind-404s, suspended-write gate intact;
Dev read-only; Test via isolated harness. No P0/P1 introduced; 2 real bugs found by tests and
fixed (inverted read/unread boolean; mock-route overlap documented as harness hygiene).
Full E2E blocked/unchanged. Batch64 anomaly: no new evidence, still open.
Four-hour active-development budget honored in effort; only completed verification claimed.
No external delivery, no pilot/production readiness. Batch69 not started.
