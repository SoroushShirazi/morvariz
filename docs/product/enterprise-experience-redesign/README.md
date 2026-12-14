# Enterprise Experience Redesign (MP01) — README

Scope decision (read first): Batches 107–109 already delivered the navigation system, responsive shell, design-system consistency review, V1 freeze, and RC evidence. MP01 therefore runs as **audit + surgical waves**, not a from-scratch restyle: every change must beat the verified baseline without regressing 102 mocked + 70+ real specs.

- `audit.md` — route inventory (43 org routes), findings, friction, baselines (15 PNGs in `evidence/base-*`).
- Wave 1 (implemented + verified): page-eyebrow ↔ nav-IA alignment (26 pages), `wave1-*.png`.
- Wave 2 (implemented + verified): shared-surface rhythm — `Page` header hairline divider + tracking-tight title (all pages), `Section` title 1rem + tracking-tight, table thead 2px strong bottom border. `wave2-*.png` (light dashboard/members + dark dashboard).
- Deferred with reasons: whole-app breadcrumb system (P3), wholesale component restyle (risk > gain on a verified tree).
- Remaining docs: direction, tokens, IA, navigation, shell, patterns, components, dashboard, data, forms, responsive, RTL/LTR, a11y, performance, visual regression, test results, implementation inventory, remaining issues.
