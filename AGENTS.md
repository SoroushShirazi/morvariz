# AGENTS.md — Morvariz

Morvariz is a dental-laboratory operating system: one auditable case record
from prescription intake to delivery, with production, QC, files, finance,
inventory, equipment, and clinic collaboration attached to it.

## Stack

- Frontend: React 19, Vite 7, TypeScript, Tailwind 4, React Router 7.
- Backend: ASP.NET Core (net10), EF Core, SQL Server, clean architecture.
- i18n: dictionary-backed Persian (`fa`), English (`en`), Arabic (`ar`), German
  (`de`). Persian and Arabic are RTL.

## UI and design work

For any screen design, redesign, or design-to-code task, load the project skill
`stitch-dental-lab-os` and read:

1. `.stitch/DESIGN.md` — design system and anti-patterns.
2. `.stitch/SITE.md` — product scope, route map, boundaries.
3. `frontend/src/index.css` — executable design tokens.
4. The closest existing page/component before inventing a new pattern.

The 16 vendored Google Stitch skills live in `.agents/skills/stitch-*`.
Do not edit vendored skills by hand; update them with:

```powershell
node scripts/sync-stitch-skills.mjs
```

Stitch MCP is required for live Stitch generation. See
`docs/design/stitch-skills.md` for the one-time `opencode mcp add` setup.

## Non-negotiable UI rules

- Design loading, empty, error, permission, and success states.
- All four locales; no raw keys, no lorem ipsum, no English-only Persian UI.
- RTL with logical properties; zero letter-spacing on Persian/Arabic.
- Keyboard-first, visible focus, 44px touch targets, semantic headings.
- Motion on `transform`/`opacity` only; respect `prefers-reduced-motion`.
- No scroll-driven header resize, no large-surface backdrop blur, no layout
  shift while scrolling.
- No invented metrics, certifications, vendors, availability, or customer
  counts. Status labels reflect real server state. Demo screens are labeled.
- Marketing uses deep teal/porcelain/midnight; the app uses porcelain, navy
  sidebar, blue action, clinical teal. No generic AI gradients or badge soup.

## Validation

```powershell
cd frontend
npm run verify
npm run build
npx playwright test e2e/landing.spec.ts --project=desktop-1280
```

Run the Playwright spec that matches the surface you changed. Do not claim a
change is done if typecheck, build, or the relevant flow fails.
