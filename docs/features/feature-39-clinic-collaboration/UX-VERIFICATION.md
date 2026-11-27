# Feature 39 — UX-VERIFICATION.md

Routes exercised: `/portal/cases/:caseId` (collaboration section with six
tabs), deep links preserved (case id + tab state is URL-stable through the
case page; reload re-fetches server state — verified in E2E).

## Screenshots (genuine, isolated Test DB, synthetic data)

`docs/features/feature-39-clinic-collaboration/evidence/`:

| File | Covers |
| --- | --- |
| collab-workspace-en.png | case page + collaboration entry, desktop EN |
| collab-discussion-en.png | discussion list + session detail |
| collab-comment-en.png | item + threaded comment + resolve controls |
| collab-request-en.png | revision request list + detail |
| collab-annotation-en.png | image viewer + markers + annotation list |
| collab-approval-en.png | approval form + decision record |
| collab-history-en.png | chronological history (activity + ticket/design events) |
| collab-files-en.png | shared files (case file + session pin origins) |
| collab-workspace-fa.png | Persian RTL desktop |
| collab-isolation-fa.png | cross-clinic blind 404 state (FA) |
| collab-mobile-fa.png | 390px mobile, no horizontal overflow |
| collab-tablet-fa.png | 768px tablet, no horizontal overflow |

## Viewports

- 1280 desktop (both E2E tests), 1024/768 tablet and 390/360 mobile checked
  in-test via `scrollWidth - clientWidth <= 1` assertions (E2E test 2).
- Layout: tabs scroll horizontally on narrow screens; discussion/file grids
  collapse to one column; primary actions keep ≥40px touch targets; no
  hover-only controls.

## Localization (fa/en + ar/de strings present)

- Persian RTL: `dir=rtl` asserted in-test; Jalali dates via existing
  `formatDateTime`; directional icons not mirrored (no directional icons in
  this workspace — chevrons in the case list are `dir`-aware globally).
- English LTR: full journey asserted.
- Mixed Latin identifiers (case numbers, file names) render with `tnum` and
  `dir=auto` on user content; switching language never rewrites stored
  messages/anchors/reasons (labels only).

## Accessibility

- Landmarks: `tablist`/`tab` with `aria-selected`, `listbox`/`option` for
  session lists, `role=status` for pending work and connection state,
  labelled form fields everywhere (`aria-label` on icon-less inputs).
- Focus: native buttons/inputs; dialogs are inline forms (no focus traps
  needed); no focus theft on live updates; polite pill (`trkUpdatesNew`)
  instead of assertive announcements.
- Contrast: existing design tokens (`--ok/warn/accent-soft` pills on
  `--surface`); touch targets ≥40px; reduced-motion: no animation except the
  existing pulse pill (CSS-free, text-only).
- List alternative for every spatial UI (annotation list mirrors markers).

## Defects found and fixed during verification

- E2E assertions hit strict-mode duplicates (list + detail render the same
  title) — fixed with `.first()` scoping, no product change.
- Annotation image select empty while files load — test now waits for the
  rendered `<img>` instead of assuming load timing.
- History `or()` matcher resolved to 5 elements — scoped to the unique hint
  text.
- Backend gap (real): read-only accounts could post session content — fixed
  with the write gate (`EnsurePortalSessionAsync(..., write)`), covered by
  `Portal_ReadOnly_Account_Can_View_But_Not_Contribute`.
- E2E environment gap (real): `DentalLabOs_Test_E2E` was behind M90–M116
  (design factory targets `DentalLabOs_Design` by default; env override
  documented) — applied via `DENTALLAB_DESIGN_CONNECTION`, no data touched.

## Remaining limitations

- No 3D annotation UI for clinic (documented scope decision).
- Long histories (500+ items) paginate server-side for items (500 cap) and
  activity (100 cap) but the history tab uses take≤100 without infinite
  scroll — acceptable for the current data volumes, noted for follow-up.
