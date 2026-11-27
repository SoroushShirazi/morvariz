# Navigation Registry Design (Batch107)

`NAV_GROUPS: NavGroup[]` is the single source of truth (`frontend/src/components/layout.tsx`).

- `interface Dest { key: NavLabelKey; to: string; end?: boolean }` — 39 real routes, zero invented.
- `interface NavGroup { id: string; titleKey: <8 i18n keys>; keys: NavLabelKey[] }`.
- `visibleDests` = `dests` filtered by `hasPerm` (server remains authorization authority; frontend only hides).
- `groupTitles` memoizes translated titles per `t`; drawer + sidebar share the resolved array via `navShared`.
- `routeKeyOf(pathname)` maps `/price-lists` → `priceLists`, `/quality-center` → `qualityCenter`, strips trailing slashes/query; `activeGroupId` keeps the active group open.
- Group expansion state: `openGroups: string[] | null` (`null` = all open, the default). User toggles collapse individual groups; navigation auto-reopens the active group.
- Pins: `NavLabelKey[]`, max 6, `localStorage` via user-scoped `prefs` (`navPins`); collapse likewise (`navCollapsed`). Re-synced on `dl:prefs-user` + auth `ready` because the access token lives in memory and the first render is anonymous.
- Search: `navQuery`/`drawerQuery` filter `labels[key]` + key substring; hits show group context; `Escape` clears.
- Audit result: 39/39 dests reachable (was 38/39 — `subscription` orphaned).
