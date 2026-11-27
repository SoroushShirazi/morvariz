# Token Inventory (MP09 — actual, verified)

Owner: `frontend/src/index.css`. No Tailwind config, no CSS modules, no second token source.

| Category | Tokens | Theme support | Verified |
|---|---|---|---|
| App color (semantic) | `--bg/bg-deep/surface/surface-elevated/surface-tint/ink/ink-2/ink-3/border/border-strong/accent/accent-ink/accent-soft/on-accent/accent-2/craft/ok/warn/err/info (+softs)/rail` | light `:160-190` + dark `:230-260`, accents `:277-312` (blue/teal/violet override accent quartet only) | `check-i18n` n/a; visual EN/DE/AR/FA shots |
| Sidebar chrome | `--side-bg/bg-deep/ink/faint/line/hover/active` | fixed navy both themes (intentional) | shots |
| Marketing | `--m-*` (teal/paper/cream/night/cyan) scoped `.marketing` | own night handling | untouched |
| Spacing | `--sp-1/2/3/4/6/8/12` + `--dense-*` (section/cell/nav/input heights) | theme-independent | under-consumed (Tailwind scale preferred) — documented, not forced |
| Radii | `--r-sm/md/lg/pill` | same | Pager/Dialog/Popover consume |
| Shadows | `--shadow-1/2` light+dark | dark uses black elevation (intentional) | shots |
| Motion | `--dur-micro/std/panel`, `--ease-out/spring` | + global reduced-motion kill + `useReducedMotion` + canvas guards | tests pass |
| Layering (MP09 new) | `--z-base/sticky/nav/overlay/popover/modal/toast/critical` | same | Dialog/Popover/Inspector/nav/drawer migrated |
| Breakpoints (MP09 new) | `--breakpoint-sm/md/lg` = 40/48/64rem | documents Tailwind sm/md/lg + 767px query | code + shots |
| Typography | `--font-sans/display/mono/ar/latin`, `--text-xs–2xl`, latin vs FA/AR leading | per-script stacks + tracking rules | 4-locale shots |
| Focus | `--focus-ring` + `:focus-visible` rules | both themes + canvas + marketing variants | keyboard E2E |

Removed: `.status-pill` CSS (dead — zero TSX usage, verified by grep).
Kept deliberately: `role=note` (valid ARIA), hand-rolled icons (consistent set), inline feedback instead of toasts, skeleton-only loading.
