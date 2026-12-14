# i18n Hard-Coded String Audit — 2026-11-15 (static, automated assist + human triage)

Method: exhaustive grep over `frontend/src` (excluded: i18n dicts, tests, comments,
console, CSS, URLs, technical ids) + per-hit render-path check. Product code NOT
touched (frozen for running suite); fixes queued post-landing with re-verification.

## P1 — user-visible, fix with localized keys

- Scheduling weekday header consts (`Scheduling.tsx:57-58`, fa+ar hardcoded, en/de unclear) — move to dict.
- Calendar month nav aria-labels (`ui/calendar.tsx:189,198`): fa-only + English fallback, missing ar/de.
- InventoryCenter: 7 English labels/placeholders (`Reorder`, `Unit cost`, `Currency`+`USD`, `Code`, `Case ID`, `Task ID`, `Reservation ID`); raw option lists (None/Lot; Active/Restricted/...; location types); `Cases`/`Tasks` dt; `Case` th; unit codes row.
- EquipmentCenter: 7 raw status/lifecycle/option sets + 2 raw enum renders (`reviewStatus`, `result`, `calibrationApplicability`).
- ProductionExecution: full ops table header row + `Plan`/`Minutes` + `scopeKind`/`status` raw pills.
- Analytics: `done30d` key leak; `NCR` raw. Reports: `SKU` raw. Commercial: 4 slug options shown raw.
- AutomationBuilder: `placeholder="true / false"`; `?? 'Draft'`; `priority ?? 'Normal'`; `changeSummary` hardcoded English default (persisted to server — needs migration-safe handling, NOT a blind label swap).
- Branding: `hex` suffix in aria-label (all locales).
- PrecisionMeasurement: English-only `aria-label="Computed section profile"`.
- Login Caps-Lock hint + `0912…` phone placeholder: English/Iranian-only examples shown in all locales.
- Partners: technical placeholder examples (`https://…`, `auth-failure`, `denied`).

## P2 — architecture note (no user impact today)

- `academyLearn.ts` carries its own inline fa/en/ar/de via local `T()` — fully translated but bypasses the dictionary system + `check:i18n`; migrate to `automationStrings`-style dict entries when touched.
- Landing demo card (`Northside Dental`): verify whether it renders on any production route; if demo-only, confirm labeling or remove.

## Explicit non-findings (closed, no action)

Dev-only thrown errors; status-enum comparisons; numeric/unit examples; vendored unused ticket-stub-footer.
