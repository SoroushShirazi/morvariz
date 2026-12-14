# Notification API and Services

## Service (`src/DentalLab.Application/Notifications/NotificationService.cs`)
- `CreateAsync(org, recipientUserId, event, category, resourceType?, resourceId?, caseId?, actorMembershipId?, ct)`:
  validates recipient/event/category against allowlists; check-then-insert by `DedupeKey`
  (existing key → success with existing row, never a conflict); stages into the ambient UoW —
  the CALLER commits (same transaction as the business change). No `SaveChanges` inside.
- `ListAsync(ctx, category?, unreadOnly?, from?, to?, page, pageSize)`: `notifications.read`
  gate; recipient pinned to `ctx.UserId`; category allowlist; date-range validation; paging
  clamped (`page<=0→1`, `1..200→50`).
- `CountUnreadAsync(ctx)`: same gate + pin.
- `SetReadAsync(ctx, id, read)`: gate + suspended-org write gate (`EnsureWritableAsync`,
  same precedent as `TaskSavedViewService`); row must match `(OrgId, RecipientUserId)` else
  blind 404; concurrency conflict → 409-style `Conflict`.
- `MarkAllReadAsync(ctx)`: gate + write gate; returns marked count; same conflict handling.
- Policy constants: `NotificationEvents` (10 types) + `Categories` (5).

## Store (`Ports/NotificationStores.cs` + `Infrastructure/Notifications/NotificationStore.cs`)
`GetAsync / FindByKeyAsync / ListAsync / CountUnreadAsync / AddAsync / MarkAllReadAsync` —
all reads `IgnoreQueryFilters` + explicit `(OrgId, RecipientUserId)` pins (defense in depth).

## Endpoints (`src/DentalLab.Api/Endpoints/NotificationEndpoints.cs`, `MapNotifications`)
- `GET /api/v1/notifications` (list; all params optional/defaulted) — `perm:notifications.read`.
- `GET /api/v1/notifications/unread-count` → `{unread}`.
- `PATCH /api/v1/notifications/{id}/read` `{read:bool}` → `{notificationId, readAtUtc}`.
- `POST /api/v1/notifications/read-all` → `{marked}`.
- No org/user id in any path (nothing to tamper with); recipient is the server context.
- Consistent problem+json errors via `ProblemFactory` (`Fail` helper mirrors asset endpoints).

## Permission wiring
- `notifications.read` already existed in `PermissionCatalog.All` but was granted nowhere.
  New orgs now seed it on Administrator + Member roles (`OrganizationService.MemberPermissions`
  + admin set); owners bypass via `Has()` regardless. Existing orgs grant it through the
  roles UI (catalog-validated). Dentist-portal role untouched (portal ceiling).
- Suspended organizations: reads allowed, `SetRead`/`MarkAllRead` blocked (403), matching
  REQ-ORG-01 and the saved-views precedent.
