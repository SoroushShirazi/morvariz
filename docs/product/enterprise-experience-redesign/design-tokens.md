# Design Tokens (MP01 — as-built inventory, `frontend/src/index.css`, 153 declarations)

Colors: `--bg/--surface/--surface-tint/--ink/--bg` content set; `--side-bg/--side-bg-deep/--side-ink/--side-faint/--side-line/--side-hover/--side-active` shell set; `--accent/--accent-ink/--accent-soft`, `--rail`; status via Pill tones; `--border/--border-strong`; `--shadow-1`; focus uses accent outline.
Typography: `--font-display`, `--font-ar`, body system stack; eyebrow style (uppercase via CSS, letterspaced, Latin only); `tnum` numerals.
Spacing: scale via Tailwind + `--dense-*` prefs (comfortable/standard/compact densities).
Radii: `--r-sm/--r-md/--r-pill` + card/panel/dialog values.
Elevation: `--shadow-1`, dialog/drawer z-tokens (z-40/50), backdrop blur note.
Motion: `--dur-micro/--dur-std`, ease-out curve; transitions exclude transform (jitter guard); `prefers-reduced-motion` global kill.
Dark/light: dual token blocks verified in evidence (light Demo shots; dark Batch107 shell shots). No second theme system.
Rule: no one-off values in new code — extend tokens, per Wave-1 precedent (zero new tokens needed).
