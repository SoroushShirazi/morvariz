# UI / UX Visual Audit — 2026-12-15

Automated full-page visual capture of the public/auth surfaces and every
static workspace route in Persian (RTL, light theme), plus responsive mobile
capture at 390×844. Captured with Playwright (system Chrome) against the
isolated stack (`:5490` WEB, `:5499` API, `DentalLabOs_Test_E2E_phase2`).

## Coverage

* **74 desktop screenshots** at 1440×900 full-page: 8 public/auth pages
  (`/welcome`, `/login`, `/register`, `/forgot-password`, `/reset-password`,
  `/confirm-email`, `/invitations/accept`, `/gate`) + 66 workspace routes
  (home, members, account, clinics, customer-accounts, catalog, cases, intake,
  workflow, queue, production, control-tower, scheduling, cadcam, copilot,
  shipments, procurement, finance, reports, exceptions, quality, desk, release,
  imports, assets, documents, forecasting, notifications, work, overview,
  overview/executive, ops, price-lists, commercial, branding, customer-success,
  inventory, inventory-center, execution-center, equipment, equipment-center,
  knowledge, knowledge-assistant, automations, integrations, quality-center,
  quality-intelligence, enterprise, academy, analytics, partners, subscription,
  roles, invitations, branches, audit, records, studio, studio-home, tooth-map,
  reviews/new, org-structure, workflows, tasks, onboarding, search).
* **74 mobile screenshots** at 390×844 full-page for the same routes.
* **7 dynamic detail screenshots** for seeded lab data: case detail,
  presentation, chart, job-pack, intake/case, clinic detail, catalog item detail.
* Diagnostics captured on every route: horizontal overflow, page errors,
  failed HTTP responses, raw i18n keys, h1 text.

Contact sheets in `desktop-contact-sheets/` (9 sheets) and
`mobile-contact-sheets/` (7 sheets) show all 148 screens; representative final
screens after the fixes are in `final-screens/`. Raw full-resolution captures
are under `%TEMP%/opencode/ui-audit-final/`.

## Result

* **0 horizontal-overflow pages** on desktop and mobile.
* **0 page errors / raw keys.** The only console/network noise is the
  documented missing SaaS tenant/subscription 404 on an unprovisioned
  workspace, which the page already renders as an honest empty state.
* The automated English-sentence scan over all Persian routes now reports
  only technical identifiers (audit IDs, MIME type, permission scope codes).

## Defects found and fixed

1. **RTL segmented-tab indicator landed at the empty opposite edge** on
   Quality Center and Quality Intelligence. The sliding pill used
   `offsetLeft` with `inset-inline-start`; in RTL that draws the pill on the
   far left instead of under the active tab. Both components now position the
   indicator with physical `left` matching `offsetLeft` (same as Workflow
   Intelligence, Document Intelligence and Production Forecasting).
   `e2e/ui-localization-rtl.spec.ts` pins indicator-vs-active alignment after
   keyboard movement.
2. **Untranslated English caveat sentences in Persian workspace**: mapped the
   server's stable English notes/labels through the active dictionary and
   added four-locale copy for:
   * Equipment Center data limitations (5 notes)
   * Customer Success notes (quality/clock/small-sample — existing keys wired)
   * Reliability/Ops notes and Release database note
   * Analytics: Executive section labels/states/notes, metric-catalog label,
     production cycle clock, material/finance/customer/supply/branch notes,
     executed-from-saved note
   * Enterprise Center finance/caps/branch-capacity/consolidated notes
   * Inventory Center data limitations (2 notes)
   * Production Execution data limitations (3 notes)
   * Governance Records evidence labels (10 sections)
   * Automation template cards (4 templates: name, description, category,
     safety note) with localized copy used when creating from a template
   * Branding email preview defaults to the active UI language; template
     options are localized labels instead of raw keys
3. **Catalog effective-price basis** showed raw server strings (`base price`,
   `list …`, `override (clinic …)`); now localized via `basisLabel`.
4. **Clinic detail commercial note** and **Commercial case-estimate preview
   note** were raw server English; now localized.
5. **Clinic recent-activity timeline** showed English labels
   (`Prescription submitted`, `Contact added`, …); now mapped by event label
   with localized feedback score.
6. **Tooth selection surface** used English source defaults for status legend,
   model-only 3D disclaimer, no-treatment disclaimer, provenance and
   selection controls; all ten strings now come from the four-locale
   dictionary.
7. **Stale E2E specs repaired (test-only, no weakening)**:
   `app-shell.spec.ts` updated to the current not-found page and permission
   wording; `crm.spec.ts` scoped ambiguous labels, used the real calendar
   range picker, asserted the localized basis/price formatting, and tested
   the inline client validation guard instead of clicking a disabled button.

## Known limitations left explicitly out of this change

* 53 native `<input type="date">` controls across older forms still show the
  browser's native date placeholder/format (`mm/dd/yyyy` under an en-US
  Chrome profile); converting every form to the in-app Jalali/Gregorian
  calendar is a larger cross-module change. Price lists already use the
  in-app calendar range picker.
* 8 native `<input type="file">` controls keep browser-native "No file chosen"
  wording inside custom dropzones.
* Home "recent activity" can show raw audit action codes for event types not in
  the lifecycle label switch; these are technical identifiers, not sentences.
* Pre-existing feature scope decisions (OAuth/SMTP/ExternalIdentity,
  cancel-case, trial/grace, export⇒execute) remain with the product owner.
