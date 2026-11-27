# Morvariz — UX & Accessibility Standards

Design tokens and patterns: `frontend/DESIGN-SYSTEM.md` (authoritative).
This file records the enforceable rules plus the current gap list (2026-10-21).

## Rules
1. Every screen: loading (Skeleton), empty (Empty + next action), error (ErrorBox +
   retry), success only after server confirmation.
2. Destructive/consequential actions: explain effect first, require explicit confirm.
   No `window.prompt`/`window.alert` in new work; remove on touch.
3. Mutations refresh their own data (useMutation + refresh); no silent failures.
4. Errors localized via code interpreter; never raw exception text.
5. RTL (fa/ar) and LTR (en/de) verified per screen; `.tnum` LTR islands for codes.
6. 44px minimum touch targets; visible focus; Esc closes dialogs/drawers.
7. Reduced-motion: static frames, instant state changes (global kill-switch).
8. No horizontal overflow 320→1920 (E2E enforced).

## Current gaps (Track A backlog, each = one E2E-backed fix)
- UX-01: DONE (2026-10-21) — all 7× `window.prompt` + `window.confirm` replaced by
  shared `ConfirmDialog`/`ReasonDialog` (`ui.tsx`); zero `window.prompt/confirm/alert`
  call sites remain in `frontend/src` (verified by grep; only a code comment mentions them).
- UX-02: DONE (2026-10-21) — explicit confirms for reactivate ×3 (members/catalog/
  clinic), task cancel, file delete, invoice issue, role delete, branch deactivate,
  invite revoke, inventory deactivate/reactivate. Covered by `ux-hardening.spec.ts`,
  `finance.spec.ts` (issue confirm), `files.spec.ts` (delete confirm).
- UX-04: DONE (2026-10-21) — `Queue.tsx` `writeParams`/`gotoPage` persist full filter
  + tab + page state in the URL; covered by `ux-hardening.spec.ts` (both viewports,
  incl. reload retention).
- UX-03: REJECTED after investigation — CaseDetail `run()` already refreshes
  tasks/inspections/onChanged on every mutation; no stale-task defect found.
- UX-05: DONE (2026-10-21) — ops KPIs show an em-dash placeholder while loading
  (`opsPending` in `Home.tsx`) and an inline `ErrorBox` + retry on ops-query
  failure instead of silent zeros; rest of dashboard still renders. Covered by two
  `ux-hardening.spec.ts` tests (delayed-route pending, aborted-route failure+recovery).
- UX-08: DONE (2026-10-21) — resend-confirm distinguishes server answers (ApiError →
  anti-enumeration "sent") from transport failures (honest inline error, form kept
  for retry). Covered by `ux-hardening.spec.ts` (abort-then-recover, both viewports).
  Password-confirm field still open (minor; a future auth slice may add it).
- UX-06: DONE (2026-10-21) — catalog-item and price-list creation expose explicit
  unit/currency inputs (visible defaults `pc`/`USD`, server still validates 3-letter
  codes). Covered by `ux-hardening.spec.ts` (EUR item + list, both viewports).
- UX-07: DONE (2026-10-21) — audit filter is local-draft + explicit Apply (no
  per-keystroke queries); pager has back/next with correct labels, page indicator,
  honest disabled states, and renders on empty pages; actor cells carry the full id
  as `title`. Covered by `ux-hardening.spec.ts` (both viewports).
