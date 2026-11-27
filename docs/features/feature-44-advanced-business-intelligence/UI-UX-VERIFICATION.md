# Feature 44 — UI/UX Verification

Route: `/org/{orgId}/analytics` → **Reports** tab (`?tab=reports`). The tab is one of the
existing analytics tabs; no new navigation destination was invented.

## 1. Workspace and interaction model

Each saved report is a compact card. The summary row is the expand control
(`aria-expanded`), showing name, report type, pinned metric version, shared state and
last update. The row exposes **Run report** and **Server CSV export** without expanding.

Expanded content, in reading order:

1. **Share / Unshare** and **Delete**.
2. **Execution result** — generated-at (localized), execution note (pinned vs current
   catalog version, window, unavailable codes), then one section preview per section
   (first six rows/six columns, or scalar object fields; deep JSON summarized, never
   dumped).
3. **Schedule** — frequency select (Daily/Weekly), apply button, the fixed-UTC hint, and
   the current schedule row with next run, enabled state and enable/disable/remove.
4. **Run history** — status pill, manual/scheduled, timestamp, error text, and
   **View result** for runs that stored an artifact; the 50-run retention note.

Empty section data and failures are explicit: unavailable sections render the error code
in the note; a missing artifact says "No result is available", never zeroes.

## 2. States handled in the UI

| State | Behaviour |
|---|---|
| Initial load | `Skeleton` for the report list; skeleton for runs/schedules |
| No saved reports | `Empty` ("Nothing here yet.") |
| Run in progress | Button label changes to "Running…" and is disabled |
| Run failed | `ErrorBox` with the server problem; failed run remains in history |
| No runs yet | "No runs recorded yet." |
| No schedule | Empty line + create controls |
| Schedule disabled | Muted "Disabled" pill; Enable action |
| Export in progress | Button disabled via mutation busy |
| Export success | "Export downloaded." |
| Export failure | `ErrorBox` |
| Invalid schedule frequency | Server `validation` surfaced in `ErrorBox` |
| Unauthorized action | Server `403` surfaced in `ErrorBox`; no fake success |
| Empty executed section | `(empty)` in CSV; preview shows the raw value |
| Cross-org / foreign id | `404` blind error |

There is no infinite spinner: every fetch has loading, error and empty branches.

## 3. Screenshot inventory (genuine captures)

All captured from the running app against `DentalLabOs_Test_E2E` by
`frontend/e2e/mp44-evidence.spec.ts`.

| File | Viewport | Locale | Scenario |
|---|---|---|---|
| `evidence/reports-empty-en.png` | 1280×800 | EN | Reports tab with no saved reports (empty state) |
| `evidence/reports-executed-en.png` | 1280×800 | EN | Production report executed: generated-at, note, section previews, history |
| `evidence/reports-scheduled-en.png` | 1280×800 | EN | Weekly schedule row (next run), run history, "View result" |
| `evidence/reports-fa.png` | 1280×800 | FA (RTL) | Expanded report, Jalali date, translated controls, active schedule |
| `evidence/analytics-customers-labels-en.png` | 1280×800 | EN | Customer KPIs: "Active cases (now)" vs "Cases in the last 30 days" |
| `evidence/reports-wide-en.png` | 1440×900 | EN | Wide desktop layout |
| `evidence/reports-tablet-en.png` | 768×1024 | EN | Tablet layout |
| `evidence/reports-mobile-en.png` | 390×844 | EN | Mobile layout |

Responsive checks: the card header wraps (title + actions), the report form grids collapse
from two columns to one, result tables scroll horizontally inside their own container
rather than creating page overflow, and the schedule/history rows wrap. No horizontal
page overflow was observed at 390 or 768.

## 4. Persian RTL and localization

- The whole workspace mirrors: sidebar on the right, content start-aligned to the right,
  controls ordered right-to-left.
- Labels, hints, statuses, empty states and notification copy are translated in **fa/en/ar/de**
  (`frontend/src/i18n/analyticsBiStrings.ts`, 100% key coverage checked by
  `npm run check:i18n`).
- Dates and numbers render through the existing locale helpers; the Persian screenshot
  shows a **Jalali** next-run date (۱ آبان ۱۴۰۵) while the hint states the underlying
  UTC rule (06:00 UTC).
- Report names, types and section keys are identifiers and are intentionally not
  translated.

## 5. Accessibility

- The expand control is a real `<button>` with `aria-expanded`; the accessible name is the
  report summary.
- Result previews use `<table>` with `<th scope="col">`; scalar previews use `<dl>`.
- Status is communicated by text + pill label (color is never the only signal).
- All actions are keyboard reachable with the shared focus ring; buttons have visible
  labels.
- Charts do not exist in this view, so no chart alternative text is required.
- Motion is limited to the existing design-system transitions and respects reduced-motion
  styles globally.

## 6. What was not verified visually

- A denied/forbidden state in the browser (needs a second seeded role; integration tests
  cover the service-level denials).
- Very large reports (>6-row sections) are previewed, not fully paged; CSV is the complete
  artifact.
