# Batch 68 Baseline & Plan

HEAD `bacb410` detached, 81 status entries (pre-existing Batch47–67 stack + docs). Ports `:5173` foreign (untouched), `:5199`/`:5190` free. No commits/push/clean; narrow patches only; Dev read-only; Test via isolated harness.

## Batch67 recovery verification (done, from source — not assumed)
- `Infrastructure/Files/AssetStores.cs`: `AddAsync(DigitalAsset)` L65 + `AddAsync(CaseAssetLink)` L105 both present; `SearchAsync` L33, `ListCaseRefsAsync` L95 intact.
- `Application/Files/DigitalAssetService.cs`: `DownloadedAsset` L33, `AssetSearchItem/Page` L29/31, `SearchAsync` L216 intact.
- Batch67 docs (11 files) preserved; no Batch65/66/67 file will be overwritten except narrow additive edits.

## Architecture answers (event delivery)
1. Outbox IS transactional (`OutboxWriter.EnqueueAsync`, same-DbContext enqueue; duplicate EventId returns original row). BUT only audit records + jobs use it today — no business-event stream exists.
2. Dispatcher exists: `OutboxRelay` (BackgroundService, at-least-once, exp-backoff retry, dead-letter, RowVersion multi-instance safety).
3/4. At-least-once; retries recorded (`DispatchAttempts/NextAttemptUtc/LastError`); failures retained (dead-letter).
5. Multi-instance safe via RowVersion loser-detaches.
6. Notification persistence happens in the business UoW (same `SaveChanges`), NOT a second worker.
7. Recipients: `Membership.UserId` via `IMembershipStore.GetAsync`; clinic members only via manual `ListByOrgAsync` + `DentistPortalScope` join (no list-by-clinic store) — portal push deferred for this reason.
8. Tenant: global `OrgId` query filters + explicit per-query pins; recipient pinned to `ctx.UserId` server-side, never from client.
9. Reliable source events: case/task/ticket assignment, QC fail, rework creation, review request/resolution — all with stable ids + legitimate recipients (details in `workflow-event-integrations.md`).

## Decision (no second event bus, no new worker)
Direct same-UoW creation via `NotificationService` called from the 8 policy sites; idempotency = check-then-insert + unique `(OrgId, DedupeKey)` backstop (mirrors outbox INV-012 + rework app-level idempotency). Inbox rows carry NO resource labels — list shows localized event templates; detail expansion fetches the resource live through its existing authorized endpoint (404/403 → "unavailable", never a permission grant). Rationale in `idempotency-and-delivery.md`.

## Build order
Domain entity → config/DbSet → `dotnet ef` migration → ports/store/service/endpoints/DI → build + `NotificationCenterTests` → 8 policy insertions → frontend strings/bell/page/route/nav → mocked specs → full suite → docs → report.
