# Asset Library Implementation (`frontend/src/pages/Assets.tsx`)

Route `/org/:orgId/assets`, nav entry `assets` (`perm:assets.read`-gated, `App.tsx` + `components/layout.tsx`).

## Data contract (all server-side, one query per view)
- `GET /orgs/{id}/assets?page=&pageSize=&sort=&desc=&q=&contentType=&from=&to=&caseId=`.
- Server paginates, filters, sorts, and counts; the browser never loads the full table.
- Case filter: case-number text resolves through existing `GET /orgs/{id}/cases?q=&pageSize=1`;
  an unmatched number filters to the impossible id (never to everything).
- Uploader names resolve through the existing members roster (`users.read`-gated, same fallback
  convention as Desk: id-prefix when the roster is unavailable).

## Capabilities
1. **Search**: filename substring (server strips `%_[]^`, 100-char cap).
2. **Filters**: exact content-type allowlist (9 server-supported types), case number, date range —
   combinable, URL-persisted (Cases/Queue/Desk pattern), one-click clear.
3. **Sorting**: newest / oldest / filename / size (server allowlist `createdAtUtc|fileName|sizeBytes`).
4. **Pagination**: Batch66 pager pattern (`page / pages`, page-size selector, `PAGE_SIZES`), total-based.
5. **Views**: list + grid over the same data/permissions (no separate queries).
6. **Detail**: metadata (name, type, size, SHA-256, uploader, created), version (`vN` + predecessor
   name/version via existing `GET /files/{id}`), linked cases (case numbers via existing search,
   deep links to Case 360°), preview/download/Studio/delete actions.
7. **Selection**: per-row + page checkboxes, running `N · selected` count, sequential per-file
   authorized download of the checked set (**no bulk delete** — destructive convenience refused).
8. **Delete**: per-asset soft delete with `ConfirmDialog`, reusing `DELETE /files/{id}`; selection
   and detail close consistently after delete.
9. **States**: skeleton (incl. case-resolution wait), empty (`t.noAssets`), error with retry —
   including error-with-stale-data (error + retry shown above the empty state instead of silence).
10. **Upload**: multi-file input with server-allowlist `accept` parity, 200 MiB client pre-check
    (`t.fileTooLarge`, server remains authoritative), drag-and-drop zone with `t.dropFilesHere`
    highlight, busy guard, pending-filenames status, per-file sequential upload with first-error
    surfacing + list refresh.

## Product bugs found and fixed in this page
- **Upload FileList cleared before read**: the picker handler reset `e.target.value` before the
  async upload read the live `FileList`, so picker uploads silently did nothing. Fixed by
  snapshotting `Array.from(...)` synchronously first (proven by the RTL/upload interaction test).
- **Stale-data error swallowed**: refresh failure with a previous (empty) page showed only the
  empty state. Fixed with an inline error + retry above the empty state.

## i18n
26 keys × FA/EN/AR/DE (`assets`, `assetLibrary(Hint)`, `searchAssetsPh`, `allTypes`, `fType*`,
`linkedCases`, `uploader`, `openInStudio`, `viewList`, `noAssets`, `bulkDownload`,
`previewNotAvailable`, `sortNewest/Oldest/Name/Size`, `clearFilters`, `fromDate/toDate`,
`uploadFile`, `fileTooLarge`, `dropFilesHere`). RTL verified by browser test (fa).
