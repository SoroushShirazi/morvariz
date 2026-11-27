# Strict product pass (enterprise/ux-strict-pass)

Hands-on browser walkthrough on an isolated stack, strict assertions (zero
console errors + zero raw i18n keys per visited route, fa + en). Every defect
below was fixed in this branch the moment it was proven — no deferred lists.

## Stack

- DB `DentalLabOs_Test_E2E_strict` (fresh `dotnet ef database update`, M135+M136 applied)
- API `http://127.0.0.1:5440`, WEB `http://127.0.0.1:5540`
- Runner `frontend/e2e/strict-pass.spec.ts` (desktop-1280; kept as regression)

## Defects found and fixed (all proven in-browser)

| # | Route | Symptom | Root cause | Fix | Proof |
|---|---|---|---|---|---|
| 1 | `/portal/*` (lab staff, no clinic) | 8× `403` failed API calls + 8 console errors | Portal pages mounted unconditionally and fired every portal query | `RequirePortal` gate in `auth/gate.tsx` + 3 locale keys; children stay unmounted → zero portal API calls | strict-pass portal test: `failedApi=[]`, screenshot `fa-portal.png` shows localized wall |
| 2 | `/audit`, `/overview`, `/account`, `/` | Raw codes (`auth.login`, `organization.created`, …) | Activity rows rendered `a.action` verbatim | New `i18n/eventLabels.ts`: compositional ENTITY+VERB+QUALIFIER labels ×4 locales, 443 backend codes covered, `eventLabels.test.ts` (1772 assertions); wired into Governance (3 spots), Overview, IdentityCenter, Home (replaces ad-hoc switch) | strict-pass activity test on real `/org/:id/…` routes; screenshot `audit.png` shows «ورود به حساب» / «ایجاد سازمان» |
| 3 | `/cases` | Submit icon-button 32px (`h-8 w-8`) under the 44px rule | Overlay search/clear buttons smaller than the project's own `min-h-[44px]` primitives | Both overlays → `h-11 w-11` hit area, input padding `ps-9/pe-9` → `ps-11/pe-11` | sweep `smallSubmit` check clean on rerun |

## Triaged, NOT bugs

- `/roles` (20 raw scopes) and `/partners` (7 raw `partner.*` chips): deliberate
  mono identifiers for admins configuring OAuth/permission contracts — pretty
  labels would hide the exact string they need. Documented in code comments.
- Detail-route 404 echoes (`/cases/:fakeId` etc.): honest empty states; Chrome
  logs every non-2xx as a console error. Evidence, not product breakage.
- Native date `<input>` placeholder (`mm/dd/yyyy`) under fa: browser chrome,
  not app copy. Custom Jalali picker is a feature, tracked as P3 follow-up.

## Self-caught harness mistakes (fixed, not product bugs)

- First activity-feeds run navigated to `/audit` (no org scope) and stayed on
  org home — same URL/textLen 4×. Fixed to `/org/:id/…` + `toContain` guard.
- First case-creation run passed vacuously (no "new" button matched).
  Rewritten to require `#case-new` visible to the owner.
- Mobile audit snapshotted the boot loading screen (25 chars) — the capture
  raced the data. `sweep-shared.ts` gained an opt-in `waitForText` wait
  (existing callers unaffected); strict activity runs now wait for ≥200 chars.
  Mobile re-run: real content, labels verified, screenshot confirmed.
