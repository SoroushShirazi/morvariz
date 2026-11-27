# Security and Storage Verification (Batch67 delta)

## Backend (`GET /orgs/{id}/assets` + `SearchAsync`)
- **Tenant isolation**: store predicates pin `OrgId` on assets AND on the link subquery;
  `ListCaseRefsAsync` pins `OrgId`; service re-checks `ctx.OrgId`; endpoint rejects
  `ctx.OrgId != orgId` with 403. Proven by `AssetLibraryTests` (cross-org blind: org B never
  sees org A's rows; foreign org id with valid token → 403, never rows).
- **Permissions**: `perm:assets.read` enforced at endpoint AND service; permissionless caller →
  `forbidden`. No suspension gate on reads (established read rule: `EnsureWritableAsync` is
  writes-only).
- **Blind 404s preserved**: no new id-oracle (search returns only own-org rows; no existence
  signals for foreign ids).
- **Injection**: `q` stripped of `%_[]^` (LIKE cannot widen), capped at 100 chars; `contentType`
  exact-match only; sort allowlist (`createdAtUtc|fileName|sizeBytes`); `from>to` rejected;
  paging clamped (`page<=0→1`, `pageSize 1..200→50`). Unknown sort → `validation`, not default.
- **No new storage surface**: search reads metadata only; bytes still flow exclusively through
  the authorized `/files/{id}/content` endpoint (attachment disposition, bearer-checked, no
  public URLs, no private-path exposure).

## Frontend
- No secrets/PII rendered (uploader = roster display name or id-prefix, same convention as Desk).
- No `dangerouslySetInnerHTML`, no rich-text rendering added; ticket descriptions render as text.
- Uploaded content never executed; previews use blob URLs revoked on close.

## Database and process safety
- `DentalLabOs_Dev` strictly read-only (name-listing only, never migrated/written).
- Test writes exclusively via the documented isolated harness (`DentalLabOs_Test` + Respawn per
  test) and synthetic `mock-*`/`lib*` users; no prod/customer data; no manual Test-DB cleanup.
- No destructive git operations (no reset/clean/checkout/restore/stash/rebase), no commits, no
  pushes. Working tree stays dirty by design (pre-existing Batch47–66 stack + additive Batch67).
- Only Batch67-owned background processes stopped at the end (API + own vite); foreign PIDs
  (17168, 18204) and `:5173` never touched. `:5199` verified free before/after.
