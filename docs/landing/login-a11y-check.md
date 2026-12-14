# Login stage — accessibility check (fallback branch)

Scope: `frontend/src/auth/LoginStage.tsx` fallback branch only
(`if (failed)` → `login-stage-fallback` div + `MolarEngraving`), plus the
decorative contract of `frontend/src/landing/EngravedPlate.tsx`.
No source files were modified for this check. Line numbers refer to the
files as read for this task.

## Ground truth (what the fallback branch is)

- `LoginStage.tsx` L456–464: on WebGL/scene failure the live canvas subtree
  is replaced (keyed branch, never adopted) by:
  `<div key="plate-fallback" data-testid="login-stage-fallback" aria-hidden
  className="absolute inset-0 grid place-items-center overflow-hidden">`
  containing only
  `<MolarEngraving className="h-[86%] w-auto max-w-none
  text-[var(--m-cyan)] opacity-40" />`.
- `LoginStage.tsx` L466 (live branch) and L156 (canvas) are also `aria-hidden`;
  the stage never carries meaning — it is scenery behind the form/story.
- `EngravedPlate.tsx` L32–34: the SVG itself is `aria-hidden focusable="false"`,
  `fill="none"`, no `<text>`, no numerals, `currentColor` strokes only.
- Motion: `EngravedPlate.tsx` L77 — the single rotation is gated behind
  `motion-safe:` (static under `prefers-reduced-motion` by construction, no JS /
  SMIL / scroll listener). `LoginStage.tsx` L145 + L427–431: under reduced motion
  the live path renders one settled frame (`renderSettled`), starts no rAF loop
  and registers no parallax (parallax itself is gated on fine-pointer AND
  not-reduced, L326). The fallback path adds no motion of its own.
- Focus: the fallback subtree contains zero focusable elements (SVG, rects,
  paths only; no links/buttons/inputs, no `tabIndex`). The effect's
  `focusin`/`focusout` listeners (L333–346) only ease lighting (`focusMix`);
  nothing calls `focus()` or moves the active element.

## Checklist verdicts

| # | Criterion | Verdict | Evidence |
|---|-----------|---------|----------|
| 1 | `aria-hidden` coverage — all stage scenery hidden from AT, no meaningful content trapped inside a hidden subtree | **PASS** | Fallback wrapper `aria-hidden` (L461); inner SVG `aria-hidden` (EngravedPlate L33); live branch `aria-hidden` (L466) + canvas `aria-hidden` (L156). Fallback subtree holds zero text content, so nothing a sighted user gets is withheld from AT. |
| 2 | Contrast of story text over the stage — stage must not create unreadable text | **PASS (stage carries no text; text contrast owned by parent scrim)** | Fallback plate is decorative only at `opacity-40`, `h-[86%]`, centered behind content; it renders no glyphs. WCAG text-contrast therefore does not apply to the stage itself. Dependency (outside this scope): the parent (`AuthFrame` story column + scrim) must guarantee story-text contrast over both the wireframe and this plate — the stage alone cannot and does not claim to. |
| 3 | Focus order — stage does not insert, trap, or reorder tab stops | **PASS** | No focusable descendants in the fallback subtree; no `tabIndex`; no `focus()` calls. `focusin`/`focusout` handlers (L333–339) only set a lighting target (`focusTarget`), verified by reading L333–346. Tab order passes straight from story/form content as if the stage were not there. |
| 4 | 44px targets — every interactive target in/over the stage meets the touch size | **PASS (N/A — no targets)** | The fallback branch renders no interactive elements and registers no pointer handlers (pointer listeners exist only on the live path, L326–332, and are window-scoped). There is nothing to measure; nothing overlays the form (stage is `absolute inset-0` scenery, form sits above it in the parent). |
| 5 | Reduced motion — fallback is static; no vestibular triggers | **PASS** | Fallback adds no animation: the only motion in `MolarEngraving` is the `motion-safe:` ring spin (EngravedPlate L77), which is absent under `prefers-reduced-motion`. Live-path reduced-motion contract (L427–431: single `renderSettled` frame, no loop, no parallax) means a reduced-motion user who later loses WebGL lands on the same static plate. No SMIL/CSS keyframes outside the `motion-safe` ring. |

## Notes / residual risks (not failures)

- The `motion-safe:` ring still rotates for users WITHOUT the reduce preference
  (140 s/rev, `opacity-0.55`, decorative). If product wants the login gateway
  fully static for everyone, remove the animation class — currently a design
  choice, not an a11y defect.
- Contrast verdict is conditional by design: this file owns scenery only. Any
  future change that puts legible text INSIDE `login-stage-fallback` (or removes
  the parent scrim) must re-open criterion 2.
