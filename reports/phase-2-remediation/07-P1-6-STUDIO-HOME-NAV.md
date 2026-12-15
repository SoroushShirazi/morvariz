# 07 — P1-6: `/studio-home` orphan route and duplicate H1

## Defect

* `frontend/src/App.tsx:353` registers `studio-home` → `StudioCommandCenter`,
  but no navigation destination pointed at it. The page was reachable only by
  typing the URL, and no sidebar entry or command-palette record existed.
* The page's H1 came from `t.overview` ("Operations overview" / "نمای کلی"),
  the same title used by the operations overview page — two different routes
  with the same document heading, and the nav entry (once added) would have
  read "Overview" under the Digital group.

## Fix

| Concern | File | Change |
|---|---|---|
| Route key | `frontend/src/components/layout.tsx:173` | `slug === 'studio-home'` → `studioHome` (exact slug, before the generic return) |
| Icon | `layout.tsx:58` | own `studioHome` glyph (dashboard tiles), not the cube used by `studio` |
| Label | `layout.tsx:270` | `studioHome: t.studioHome` |
| Destination | `layout.tsx:376` | `{ key: 'studioHome', to: '${base}/studio-home' }` |
| Nav group | `layout.tsx:151` | `studioHome` first in the Digital group, before the Digital Studio workspace |
| Type | `frontend/src/components/navMeta.ts:11` | `'studioHome'` added to `NavLabelKey` |
| Page title | `frontend/src/pages/StudioCommandCenter.tsx:48` | `title={t.studioHome}` (eyebrow stays `t.studio`) |
| Copy | `frontend/src/i18n/strings.ts` | `studioHome` in fa/en/ar/de |

Copy:

* fa: `مرکز فرمان استودیو`
* en: `Studio command center`
* ar: `مركز أوامر الاستوديو`
* de: `Studio-Kommandozentrale`

## Evidence

* Route exists: `App.tsx:353`.
* `npx tsc --noEmit` → exit 0 (exhaustive `Record<NavLabelKey, string>` maps
  required the new key, so a missing icon/label cannot compile).
* `node scripts/check-i18n.mjs` → 4980 base keys × 4 locales, 0 problems.
* `npm run test:unit` includes `src/components/navMeta.test.ts` — result in
  report `14`.

## Status

**FIXED**. Not visually re-reviewed in all four locales in a browser; the
dictionary parity and type-level exhaustiveness are verified.
