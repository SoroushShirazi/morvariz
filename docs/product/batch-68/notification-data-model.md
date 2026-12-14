# Notification Data Model

## Entity (`src/DentalLab.Domain/Notifications/Notification.cs`, schema `notifications`)
| Field | Type | Notes |
|---|---|---|
| NotificationId | Guid PK | generated per row |
| OrgId | Guid | tenant; global query filter + explicit pins |
| RecipientUserId | Guid | stable user id (not membership); always `ctx.UserId` at read |
| EventType | string(60) | allowlisted (`NotificationEvents.All`, 10 types) |
| Category | string(30) | `case\|production\|quality\|design\|support` allowlist |
| ResourceType | string(30)? | `case\|task\|ticket\|review\|inspection`, null when n/a |
| ResourceId | Guid? | stable resource identity for dedupe + expansion |
| CaseId | Guid? | action-link anchor for case-scoped resources |
| ActorMembershipId | Guid? | roster-resolved at read; never a stored name |
| DedupeKey | string(200) | `{event}:{resource}:{recipient}` — stable, never timestamps |
| CreatedAtUtc / ReadAtUtc | — | read = nullable timestamp (unread toggle supported) |
| RowVersion | — | concurrency (`IsRowVersion`) |

No resource labels, no localized strings, no payload blobs are stored: the row carries
references, the client renders templates, and detail expansion fetches the live record
through its authorized endpoint (stale/inaccessible → generic unavailable state).

## Indexes (`NotificationConfigurations.cs`)
- `UX_Notification_Org_Dedupe` UNIQUE `(OrgId, DedupeKey)` — duplicate-delivery backstop.
- `IX_Notification_Recipient_Time` `(OrgId, RecipientUserId, CreatedAtUtc DESC)` — inbox list.
- `IX_Notification_Recipient_Read_Time` `(OrgId, RecipientUserId, ReadAtUtc, CreatedAtUtc)` — unread filtering/counts.

## Migration
- `AddNotificationCenter` (EF, `Migrations/`): creates `notifications.Notifications` + 3 indexes.
  Applied to Test DB via the existing `MigrateAsync` harness path; Dev never migrated/written.

## Deliberate non-goals
No preference store (no backend pref entity exists; category filtering covers the need — see
`known-limitations.md`). No email/SMS/push columns or tables. No cross-org messaging shape.
