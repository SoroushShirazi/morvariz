---
name: stitch-dental-lab-os
description: Use the vendored Google Stitch design skills inside DentalLab OS. Turns a UI idea, reference image, existing route, or Stitch project into a design that matches .stitch/DESIGN.md, then converts it to React/Vite components with RTL, i18n, accessibility, and the project's validation gates.
---

# Stitch × DentalLab OS

This is the project-specific entry point for the 16 vendored Stitch skills in
`.agents/skills/stitch-*`. Use it whenever the task is about designing,
redesigning, extending, or converting a DentalLab OS interface.

The upstream collection is Apache-2.0 and pinned in
`.agents/skills/stitch-skills.lock.json`. Do not edit vendored skill folders by
hand; update them with `node scripts/sync-stitch-skills.mjs`.

## Read first

1. `.stitch/DESIGN.md` — the semantic design system (colors, type, components,
   motion, RTL, accessibility, anti-patterns).
2. `.stitch/SITE.md` — product scope, route map, boundaries, and build rules.
3. `frontend/src/index.css` — the executable token source.
4. The closest existing page/component for the surface being changed.

If these disagree, the code wins for exact values and this skill wins for
workflow and guardrails. Fix the documentation as part of the change.

## Tool mapping (OpenCode)

The upstream skills use Claude/Codex tool names. In OpenCode:

| Upstream | OpenCode |
| --- | --- |
| `Bash` | `bash` (shell tool) |
| `Read` / `Write` | `read` / `write` |
| `web_fetch` | `webfetch` |
| Stitch MCP tools | `tools.stitch.*` / the tools exposed by the `stitch` MCP server |

On Windows, shell scripts ending in `.sh` need Git Bash or WSL. Prefer the Node
or Python equivalents when available, or run `bash script.sh` from Git Bash.

## Preconditions

- Stitch MCP is configured as the `stitch` server in OpenCode. If it is missing,
  ask the user for the Stitch MCP URL from
  <https://stitch.withgoogle.com/docs/mcp/setup/> and register it once:
  `opencode mcp add stitch --global --url "<URL>"`.
- The project design system exists at `.stitch/DESIGN.md` (it does).
- For existing-code capture, a dev server is running (`cd frontend && npm run dev`).

Do not invent Stitch project IDs or screen IDs. Discover them with the MCP
tools (`list_projects`, `list_screens`, `get_screen`).

## Choose the workflow

### A. New screen or redesign from text/image

1. `stitch-enhance-prompt` — turn the request into a specific Stitch prompt with
   DentalLab OS vocabulary (case, intake, QC, task, workcell, shade, FDI, etc.).
2. `stitch-generate-design` — create or edit screens. Generate 2–3 variants when
   the direction is not settled.
3. `stitch-manage-design-system` — attach/apply `.stitch/DESIGN.md` so variants
   share the same tokens.
4. `stitch-design-md` / `stitch-taste-design` — only when the design system
   itself needs to evolve. Update `.stitch/DESIGN.md`, not a hidden prompt.
5. Convert to code with `stitch-react-components` (web) or
   `stitch-react-native` (native — not this repo's primary target).
6. Validate and hand off (see below).

### B. Existing DentalLab OS code → Stitch

1. `stitch-extract-static-html` — capture the real route (strategy A/Puppeteer by
   default) after the user confirms.
2. `stitch-extract-design-md` — refresh the design system from source.
3. `stitch-upload-to-stitch` — upload the HTML/screens to the target project.
4. Use the `stitch-code-to-design` skill to orchestrate the same chain.

### C. Multi-page site / campaign

Use `stitch-site-md` to update `.stitch/SITE.md`, then `stitch-loop` for the
baton-passing loop. Keep the loop scoped to real routes in `SITE.md`; never
invent product surfaces that do not exist.

### D. Demo video

Use `stitch-remotion` only after the screens are stable. Do not add a video
dependency to the production app; keep video tooling isolated.

### E. shadcn/ui or dashboard adaptation

Use `stitch-shadcn-ui` for component-pattern guidance and
`stitch-react-vite-dashboard` for data-dense dashboard patterns. This repo
already uses React 19 + Vite 7 + Tailwind 4; adapt patterns to the existing
stack instead of scaffolding a second app. Ignore that skill's Web3/ethers/viem
guidance — DentalLab OS is not a Web3 product.

## DentalLab OS guardrails

- **Stack:** React 19, Vite 7, TypeScript, Tailwind 4, React Router 7. Reuse
  `frontend/src/components/ui.tsx` and existing page patterns.
- **Languages:** all copy in `fa`, `en`, `ar`, `de`; no raw keys, no lorem
  ipsum, no English-only Persian screens.
- **RTL:** logical properties (`ms/me/ps/pe/start/end`), zero letter-spacing on
  Persian/Arabic, mirrored directional icons only.
- **Data honesty:** no invented metrics, certifications, vendors, or
  availability. Status labels reflect real server states. Demo screens are
  labeled.
- **Performance:** transform/opacity motion only; no scroll-driven header
  resize; no large-surface backdrop blur; keep the header layout stable.
- **Accessibility:** keyboard-first, visible focus, 44px touch targets, real
  landmarks and headings, five data states (loading/empty/error/permission/
  success).
- **Design language:** clinical porcelain + navy sidebar + blue action; deep
  teal/cream/midnight for marketing. No generic AI gradients or badge soup.

## Output contract

Before reporting done:

1. The screen/page matches `.stitch/DESIGN.md` tokens and the existing app
   patterns.
2. Responsive at 320 / 390 / 768 / 1024 / 1440; no horizontal overflow.
3. Keyboard and screen-reader paths verified; reduced motion respected.
4. All four locales added/updated.
5. `cd frontend && npm run verify` passes.
6. `cd frontend && npm run build` passes.
7. The matching Playwright spec passes for changed flows.
8. `.stitch/DESIGN.md` / `.stitch/SITE.md` updated if tokens, routes, or design
   rules changed.
