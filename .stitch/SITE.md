# Morvariz — Site Constitution

> Long-term memory for the Stitch build loop. Update this file when the product
> scope, route map, or visual direction changes.

## 1. Identity

- **Name:** Morvariz
- **Category:** dental-laboratory operating system
- **Primary promise:** one auditable case record from prescription intake to
  delivery, with production, quality, files, finance, inventory, and customer
  collaboration attached to that same record.
- **Primary users:** lab owners/managers, technicians, QC reviewers, front-desk
  and finance staff, dentists and clinic staff (portal), platform admins.
- **Voice:** calm, precise, professional, accountable. Persian-first; never
  salesy, never vague, never inventing numbers.

## 2. Visual language

- Operational workspace: cool porcelain (`#f2f5f9`), white surfaces, deep ink,
  navy sidebar (`#0d1a30`), restrained blue accent (`#1d52de`), clinical teal
  (`#0e7c74`).
- Marketing: porcelain/cream paper, deep teal ink (`#007477`), midnight studio
  (`#081226`), luminous cyan (`#5eead4`).
- Typography: Vazirmatn (fa), Noto Sans Arabic (ar), Inter (en/de UI), Manrope
  (marketing display), Cascadia Mono (dimensions/code).
- Density: balanced 4–6/10. Clinical reading first; real tables and queues
  second.
- Motion: 120/200/280ms, ease-out; transform/opacity only; reduced motion is a
  first-class mode.
- Full details: `.stitch/DESIGN.md`.

## 3. Architecture

- Frontend: React 19 + Vite 7 + TypeScript + Tailwind 4, React Router 7.
- Backend: ASP.NET Core (net10), clean architecture, SQL Server, EF Core.
- i18n: dictionary-backed `fa` / `en` / `ar` / `de`; RTL for fa/ar.
- Design primitives: `frontend/src/components/ui.tsx`,
  `frontend/src/components/ui/*`, shared `Page` / `Section` / `DataTable`
  patterns, token-first CSS in `frontend/src/index.css`.
- 3D: three.js viewports with honest sample-geometry labels.

## 4. Public sitemap

| Route | Purpose |
| --- | --- |
| `/` | product shell entry: session gate — signed-in members land in their workspace, everyone else starts at sign-in (like an installed app) |
| `/welcome` | public marketing landing; product gallery, capability catalogue, trust/security, FAQ |
| `/login` | sign in |
| `/register` | create account |
| `/forgot-password`, `/reset-password` | password recovery |
| `/confirm-email` | email confirmation |
| `/invitations/accept` | accept an invitation |
| `/orgs/new` | create an organization |
| `/portal/*` | dentist/clinic portal: cases, order, case detail, presentation, tracking, collaboration |

## 5. Authenticated workspace map (top level)

- Workspace: home, overview, governance, workbench, tasks, workflows,
  automations, copilot, search, notifications, onboarding, academy, account.
- Dental cases: cases, intake, clinics, customer accounts, catalog, queue,
  production, control tower, scheduling, CAD/CAM, shipments, delivery.
- Digital: studio, design workspace, assets, mesh intelligence, precision
  measurement, model comparison, review rooms, case presentation.
- Quality: quality center, quality intelligence, data quality, exceptions,
  records, release, audit.
- Finance & commercial: finance, invoices, price lists, commercial, procurement,
  reports, analytics, customer success, SaaS subscription.
- Inventory, equipment, and partner/integration surfaces.
- Organization: members, roles, branches, org structure, branding, invitations.

## 6. Product boundaries (state honestly)

- The 3D studio is a review/measurement workspace, not a full CAD design engine.
- STL/OBJ/PLY are the supported server-analysis formats; GLB/glTF is viewable;
  CAD/CAM application connectors and full design authoring are planned.
- AI rules are deterministic today; model-backed AI concepts are labeled
  planned and are not presented as live.
- A dedicated dentist login portal exists; do not claim features that are not
  implemented in the current route map.
- No certification, compliance, customer-count, or ROI claims are made unless
  they are backed by a verifiable artifact.

## 7. Build-loop rules

1. Read `.stitch/DESIGN.md` and this file before generating a screen.
2. Prefer improving an existing route/component over inventing a new product
   surface.
3. Every new screen must define loading, empty, error, permission, and success
   states.
4. Every string is localized in all four languages; no raw keys or lorem ipsum.
5. RTL is designed, not mirrored at the end.
6. Marketing may be editorial; operational screens stay dense, calm, and
   auditable.
7. A design is not “done” until it is responsive at 320/390/768/1024/1440 and
   keyboard-operable.
8. Run `npm run verify` and `npm run build` before handoff; run the matching
   Playwright spec for changed flows.

## 8. Current design roadmap

- Keep the landing page on a minimal static header, real product gallery, and
  full capability catalogue. Major bands stack as overlapping rounded sheets
  (gallery/studio/security/closing); section tags are quiet pills.
- Continue the design-system extraction into `.stitch/DESIGN.md` as tokens
  change.
- Replace generic empty states with route-specific next actions.
- Expand measured, evidence-backed analytics surfaces; never add vanity metrics.
- Improve the digital studio review loop (measurements, comparisons, review
  rooms) without implying full CAD authoring.
