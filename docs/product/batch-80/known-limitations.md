# Batch80 — Known Limitations

## Product

- Local models/queue/selection/modes are session-only by design (banner
  + panel copy say so); only case assets, measurements, notes, and
  browser-local workspace (pins/angles/views/snapshots/sessions/layers)
  persist — each at its documented level.
- Contour extraction + profile measurement blocked (no robust three.js
  algorithm); deviation is a disclosed vertex-sampled approximation;
  arrowheads cut (lines carry the geometry).
- No true orthographic cameras; three-view is synchronized preset panes.
- Review comments reuse case notes (no dedicated review states, no
  fan-out notifications, no clinical-approval semantics anywhere).
- Job Pack PDFs and server-backed workspaces are future decisions.

## Verification gaps

- No physical-device testing; no large-model profiling; no full 47-spec
  gate (scoped production-adjacent coverage instead).

## Pre-existing issues surfaced (not introduced)

- Shell exit-animation stall under headless SwiftShader (URL changes,
  outlet swap delayed/stuck): P2 risk, documented in risk register;
  no shell change made (visual behavior change needs design approval).
- Exact-match `getByRole` name lookups are case-sensitive (test hygiene
  note).
- Stale Bearer on /auth/login → 401 (correct behavior; test-only impact).
- `FindAsync` vs global query filters in tests (established
  `IgnoreQueryFilters` pattern).
