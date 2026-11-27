# Design system (as-built)

## Tokens

CSS variables: `--bg`, `--surface`, `--surface-tint`, `--ink`, `--ink-2`,
`--ink-3`, `--border`, `--border-strong`, `--accent`, `--accent-ink`,
`--accent-soft`, `--on-accent`, `--ok/--warn/--err/--info` (+ `-soft`),
`--craft`, `--r-sm/--r-md/--r-lg/--r-pill`, `--shadow-1/--shadow-2`,
`--z-nav/--z-modal/--z-popover`. Dark mode + accent (blue/teal/violet) + font
scale + density via `theme/` providers. No new tokens introduced; new pages
reuse the existing scale (no random radii/shadows).

## Shared components (all in `components/ui.tsx` unless noted)

Page, Section, Pill (`ok|warn|err|info|mute|craft`), StatusText (server codes →
localized labels), Field, TextInput, Select, TextArea, Button (primary only —
no `className` prop), SecondaryButton (accepts native props), SegmentedControl
(RTL-aware tablist), Dialog (conditional-mount, no `open` prop), Popover +
PopoverItem, Pager (`PAGE_SIZES`, URL `size`), Empty, Skeleton, Loading
(CubeLoader), ErrorBox (`interpretApiError`), ConfirmDialog, ReasonDialog,
FilePreviewDialog, Timeline, `useMutation` (busy guard + single error +
refresh-on-success), `useApi` (`components/useApi.ts`).

## Page contract (applied to all 7 new pages)

`Page(title, eyebrow, description, actions?)` → `Section(title, hint,
action?)` blocks → lists with `Empty` / `Skeleton` / `ErrorBox` states →
mutations via `useMutation` + `api()` → `refresh()` on success. All user
strings via `t.*` (no hardcoded Persian/English in components).

## Typography / locale

Vazirmatn-first Persian; `lang.tsx` `dirOf`/`localeOf`/`tx`/`tmLabel`;
`format.ts` Jalali (fa) vs Gregorian (ar/en/de); `.tnum` LTR islands for codes,
phones, dates; logical properties (`start/end`, `ms-auto`) throughout new
markup; `rtl:rotate-180` for direction-aware arrows.
