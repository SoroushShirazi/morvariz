# Dental Anatomy Intelligence (MP12) — README

## A. Executive summary

Morvariz already had a derived FDI odontogram (`CaseChartService` over `CaseLine.Tooth`,
`cases/:id/chart` route, embedded chart + full-page chart). MP12 turns that static grid into a
case-aware anatomy system without creating a second chart, a second tooth model, or a migration:

- Canonical `ToothNumbering` domain model (52 FDI positions: 32 permanent 11–48, 20 deciduous
  51–85) with exhaustive Universal (1–32, A–T) and Palmer (`8┘`, `└1`, `┌1`, `8┐`, A–E) mappings.
  FDI stays the stored identity; Universal/Palmer are display-only derived notations.
- `CaseChartService` rewritten as a focused projection: batch catalog reads (`GetManyAsync`),
  notation fields, catalog category/active state, line notes, prosthesis group/unit role verbatim,
  case-level assets with scan role, permission-aware `CanAddItems`. No per-tooth `FileCount`
  (assets are case-level; no tooth↔asset link exists).
- Frontend: rebuilt `Odontogram` (four distinct glyphs, anatomical LTR canvas, roving focus +
  arrow-key navigation, dentition/notation/view toolbar, legend, accessible table view),
  shared `ToothDetailPanel` (identity in three notations, verbatim line metadata, retired-item
  warning, case files with roles, add-item + Workbench actions, honest empty states),
  integrated into `CaseDetail` (inline add dialog, `?addLine=1&tooth=` deep link) and rewritten
  `CaseChartPage` (summary stats, controls, chart/table, details, unmapped warning, mobile layout).
- Display-only notation preference persisted per user via existing `dl.toothNumbering` prefs;
  canonical data never rewritten by display changes. Chart stays anatomically LTR inside RTL UI
  with bidi-isolated codes and localized labels (FA/EN/AR/DE).
- No surfaces and no 2D/3D tooth mapping: no persisted workflow/domain source exists.
  Documented as explicit limitations with extension points.

## B. Before-and-after UX

Before: 52-button grid with capitalized kind labels, `fileCount` per tooth (misleading),
`Open` status, no notation switching, no table alternative, no deciduous distinction in UI,
old aside with minimal line info, full chart page with chart only.

After: anatomical upper/lower arches with quadrant labels and patient-right/left orientation,
recorded (accent) vs cancelled-only (dashed) vs empty vs selected (craft outline + focus ring)
with count badges, toolbar (dentition, numbering, view), legend, anatomy note, summary
(`N teeth with items`, `N active`, `N cancelled`), detail panel with FDI/Universal/Palmer,
arch/quadrant/position, kind, recorded items grouped by prosthesis group (verbatim IDs),
notes, retired warnings, case files with scan roles, add-item (Draft + `cases.update` only)
and Workbench deep link, table view with same data, deep-link `?addLine=1&tooth=` opening the
inline dialog once, full chart page with stats + details + unmapped warning.

Real screenshots: `evidence/` (12 PNGs, Test stack, synthetic Zirconia Crown, never patient data).

## C. Dental domain inventory

| Concept | Existing state | New implementation | Persistence | Verified |
|---|---|---|---|---|
| NumberingSystem | `Case.NumberingSystem` stored `"FDI"` | Unchanged; FDI canonical | `cases` table | Integration + E2E |
| Canonical tooth identity | Regex `^([1-4][1-8]\|[5-8][1-5])$` in 3 services + API | `ToothNumbering` (52 positions, arch/quadrant/kind) | None (derived) | Unit 207 + chart 12 |
| Universal/Palmer | Not implemented | Derived display notations, full mapping + round-trip | None (derived) | Unit 207 |
| Dentition | FDI ranges implied permanent/deciduous | Explicit `permanent`/`deciduous` keys + UI switch | Derived | Unit + E2E |
| Arch/quadrant/position | Chart projection only | Canonical + wire keys + UI labels | Derived | Unit + E2E |
| Case-to-tooth | `CaseLine.Tooth` (FDI string) | Reused as source of truth; no new table | `case_lines.tooth` | Integration |
| Multiple-tooth case | Multiple lines per case | Supported; `teethWithLines`, `lineCount`, table view | Existing lines | Integration + E2E |
| Restoration relationship | `ProsthesisGroupId`, `UnitRole` stored, rendered verbatim | Grouped display, no inference | Existing fields | Integration + evidence |
| Prescription | Shade/shadeSystem/material/implant fields | Rendered verbatim in detail + treatment rows | Existing fields | Integration + E2E |
| Surfaces | Absent | Not implemented (no domain source) | N/A | Documented limitation |
| 3D mapping | Asset↔case links with scan roles; no tooth↔asset link | Case-level files only; no 2D↔3D mapping claimed | Existing links | Evidence + docs |
| History | Case events/audit preserved | Unchanged; display prefs never rewrite history | Existing | Existing suites |

## D. Numbering-system verification

See `format-matrix.md` for the full 52-row FDI↔Universal↔Palmer matrix, arch/quadrant/kind,
round-trip and rejection vectors.

- Supported: FDI (stored), Universal (1–32, A–T, case-insensitive primary), Palmer (brackets).
- Permanent: Q1 `9-n`, Q2 `8+n`, Q3 `25-n`, Q4 `33-n`. Deciduous: Q5 `5-offset`, Q6 `4+offset`,
  Q7 `15-offset`, Q8 `14+offset` (letters A–T).
- Invalid rejected: `09,10,19,20,29,39,49,50,56,60,66,70,76,80,86,99,1,111,A1,01,33,00,U,AA,1A`
  plus null/blank; whitespace trimmed; `01` rejected via canonical-form check.
- Tests: `ToothNumberingTests` 207/207 (52 canonical, 52 Universal, 52 Palmer, 52 round-trips,
  13 arch/kind vectors, 21 FDI rejections, 3 trims, 8 Universal rejections, 4 case-insensitive,
  4 key stability).

Only claim implemented systems; surfaces and 3D segmentation explicitly not claimed.

## E. Odontogram capability matrix

See `format-matrix.md`.

| Capability | Desktop | Tablet | Mobile | Keyboard | Localized | Verified |
|---|---|---|---|---|---|---|
| Full chart + quadrants | Yes | Yes | Yes (scroll) | Yes (roving) | FA/AR/DE/EN | E2E + evidence |
| Dentition switch | Yes | Yes | Yes | Tab + arrows | Yes | Mock + real E2E |
| Notation switch (FDI/Universal/Palmer) | Yes | Yes | Yes | Tab list | Yes | Mock + real E2E |
| Chart/table views | Yes | Yes | Yes | Yes | Yes | Mock + real E2E |
| Tooth selection + details | Yes | Yes | Yes | Enter/Space/arrows | Yes | Real E2E |
| Unmapped warning | Yes | Yes | Yes | N/A | Yes | Integration |
| Legend + anatomy note | Yes | Yes | Yes | N/A | Yes | Evidence |
| Multi-select | No (single only) | No | No | N/A | N/A | Documented |
| Surfaces | No | No | No | N/A | N/A | Documented |

## F. 2D/3D integration

- Workbench (`/org/:orgId/studio?caseId=`) audited: case-scoped asset explorer, model loading,
  revision chains, scan roles, no tooth-segmented geometry.
- No verified tooth-to-3D mapping source exists (no segmentation IDs, no explicit mapping table,
  no upstream integration). No mapping table introduced.
- Chart and viewer are related but independent views: chart links to Workbench with case context;
  detail panel shows case-level files with roles; never highlights a mesh object from a tooth.
- Asset revision changes do not affect chart (chart derives from lines, not geometry).
- Unauthorized assets remain inaccessible via existing `cases.read` + link checks.
- Extension point: `ChartAsset` (case-level) + `ToothDetailPanel` props accept a future verified
  `toothSegmentId` without rewriting the chart.

## G. Backend and architecture

- Domain: `ToothNumbering.cs` (canonical catalog, parsing, conversions). No SVG/layout in Domain.
- Application: `CaseChartService` (projection only), `CaseService`/`CasePreflightService`/
  `StudioService` share `ToothNumbering.IsValidFdi`; `ICatalogStore.GetManyAsync` batch read.
- Infrastructure: `CatalogItemStore.GetManyAsync` (tenant-scoped, `IgnoreQueryFilters` + org check).
- API: `CaseLineRequestValidator` uses `ToothNumbering.IsValidFdi`; chart endpoint unchanged
  (`GET /cases/{id}/chart`, `cases.read`, blind 404s). No new endpoints; no new migration.
- Validation: FDI 52-position catalog; Universal canonical-form; prosthesis group/unit role
  length-checked upstream; surfaces rejected (no accepted vocabulary).
- History: lines/events/assets/audit untouched; notation prefs never rewrite stored data.

## H. Security and privacy

- Tenant boundary: `OrgId` global filters + explicit `OrgId` checks in chart/catalog/asset stores.
- Case access: chart requires `cases.read` + org match; foreign IDs are blind 404s (tested).
- Work-area ownership: lines scoped to case/org; group IDs rendered verbatim, never trusted
  across cases.
- Asset access: links listed per case/org; roles from link table; files require case link.
- Permissions: `CanAddItems = Draft && cases.update`; read-only membership sees chart but no add
  affordance (tested). Suspended-org rules preserved via existing write gates (no new mutation path).
- Privacy: chart returns catalog names/shades/notes/file names only; no patient data; no sensitive
  data in URLs (tooth codes are anatomical, not personal); screenshots use synthetic crowns.

## I. Database changes

No migration. No schema change. No data rewrite. `GetManyAsync` is a query optimization over
existing `CatalogItems`. Backward compatible. Validated in Test DB via integration tests;
Dev DB untouched (read-only policy honored).

## J. Files changed

- Domain: `src/DentalLab.Domain/Cases/ToothNumbering.cs` (new).
- Application: `Cases/CaseChartService.cs` (rewrite), `Cases/CaseService.cs` (shared validation),
  `Cases/CasePreflightService.cs` (shared validation), `Catalog/Ports/CatalogStores.cs`
  (batch contract), `Studio/StudioService.cs` (shared validation).
- Infrastructure: `Catalog/Stores/CatalogStores.cs` (batch impl).
- API: `Api/Cases/Validators.cs` (shared validation).
- Frontend chart: `pages/Odontogram.tsx` (rebuild), `pages/ToothDetail.tsx` (new shared panel),
  `pages/CaseDetail.tsx` (toolbar/legend/table/details/deep-link/full page), `theme/prefs.ts`
  (`toothNumbering` base), `i18n/strings.ts` (48 keys ×4).
- Tests: `tests/DentalLab.UnitTests/ToothNumberingTests.cs` (new),
  `tests/DentalLab.IntegrationTests/DentalChartTests.cs` (notation/assets/permission),
  `frontend/e2e-mock/batch84-chart.spec.ts` (contract-complete + 3 tests),
  `frontend/e2e/dental-chart.spec.ts` (real workflow rewrite),
  `frontend/e2e/mp12-evidence.spec.ts` (new, evidence only, not part of gate).
- Docs/evidence: `docs/product/dental-anatomy/` (README, format-matrix, test-results,
  visual-evidence, 12 PNGs).

## K. Test evidence

See `test-results.md` for exact commands and counts.

- Backend build: `dotnet build DentalLab.slnx -c Debug` — 0 errors (13 pre-existing warnings).
- Unit: `ToothNumberingTests` 207/207; full `DentalLab.UnitTests` 320/320.
- Integration (focused, isolated): `DentalChartTests` 12/12.
- Frontend: `tsc --noEmit` clean; `check:i18n` 2448×4 PASS; `vitest` 77/77 (+27 studio = 77 unique);
  `vite build` clean.
- Mocked browser: full `e2e-mock` 142/142 (incl. `batch84-chart` 3/3).
- Real browser (Test :5199 / Web :5190, isolated orgs): `dental-chart.spec.ts` 2/2
  (mobile-390 + desktop-1280); evidence spec 5/5 (desktop EN, FA, AR tablet, DE, dark mobile).
- 2D/3D mapping tests: none (no mapping implemented; honestly omitted).

## L. Visual evidence

See `visual-evidence.md` + `evidence/*.png` (12 files, routes/viewports/languages recorded).
Inspected: correct FDI/Universal/Palmer labels, arch/quadrant order, patient-right/left orientation
stable in FA/AR RTL, no clipped German compounds, dark theme contrast, touch targets scrollable
on mobile, honest empty/unmapped states, case files show Upper-arch role with `· 113 B · v1`,
group 14+15 shows shared prosthesis group with abutment/pontic verbatim.

## M. Clinical and technical limitations

- No diagnosis, treatment recommendation, suitability, compatibility, preparation approval,
  occlusion, risk, priority, or anatomical correctness claims. Software validates format and
  ownership only.
- Supported notations: FDI, Universal, Palmer only. No other systems.
- Dentition: permanent + deciduous separately; no mixed-dentition view.
- Surfaces (mesial/distal/buccal/lingual/occlusal/incisal): not implemented; no domain source.
- Multi-select: single-tooth selection only; no range/group selection.
- Restoration relationships: prosthesis group/unit role rendered verbatim; abutment/pontic/bridge
  roles never inferred from position.
- 2D↔3D tooth mapping: not implemented; no segmentation source; chart and viewer independent.
- Tooth identity ≠ patient identity; same FDI across cases are independent work areas.
- Empty tooth = “no recorded item”, never “healthy”/“no finding”.

## N. Final Git and environment state

- HEAD: `ba2f5e2` (detached), nothing staged/committed/pushed; all MP02–MP12 work uncommitted.
- Modified: 63 files (see `git status --short`); new: `.agents/`, `docs/product/dental-anatomy/`,
  `frontend/e2e/mp12-evidence.spec.ts`, `ToothNumbering.cs`, `ToothDetail.tsx`, etc.
- Pre-existing work preserved; no reset/clean/checkout/restore/stash/rebase.
- DBs: Dev `DentalLabOs_Dev` untouched (read-only); Test `DentalLabOs_Test` used via isolated API.
- Processes: stopped worktree APIs 12108 (`:5399`, unknown worktree API, inspected then stopped)
  and 15792 (`:5199`, Test API) to rebuild; restarted Test API as PID 10512 (`:5199`, Test DB,
  dev-only Jwt/Pepper, `Development`); web 20552 (`:5190`) kept; foreign 17168 (`:5173`) never touched.
- Ports: `:5199` API (Test), `:5190` web (proxies to `:5199`), `:5173` foreign untouched.
- Cleanup: evidence orgs remain in Test DB (isolated per-run `mp12ev-*`, `mp12fa-*`, etc.);
  no Dev data written; no scratch DBs created.

## O. Final readiness classification

**Functionally implemented with known limitations.**

The implemented scope (canonical numbering, interactive chart, tooth-level case intelligence,
prescription/asset/Workbench connections, 4 locales, responsive, keyboard/screen-reader,
auth/tenant/validation) is complete and verified end-to-end with real browser evidence.
Surfaces, multi-select, mixed dentition, and 2D↔3D mapping are explicitly out of scope with
documented reasons and extension points. No clinical intelligence is claimed.
