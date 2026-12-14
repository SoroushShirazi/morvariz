# Remaining Roadmap (P0→P3; first-10 vs future separated)

## P0 — critical (data/auth integrity; do first)
- P0-1 H1 `retention.manage`: gate service+endpoints, role backfill migration, tests (users.manage-only→403).
- P0-2 H3 report mutations: split to manage-level (both layers) + role updates + tests.
- P0-3 3 stale cases selectors → green suite (container-scoped fixes, no intent weakening) + gate must-pass.
- P0-4 Wire-or-remove 03–10: integrate each into Studio behind flags + renderer calls + per-module E2E (empty/error/
  permission/deep-link), or delete the claim. Dead unit libraries must not ship as "delivered".

## P1 — high (broken/incomplete core; PWA/perf honesty)
- P1-1 01/02 discoverability: nav/meta entries, unique titles, Studio/Queue/CaseDetail cross-links, useApi abort,
  boundary key incl. search, StudioErrorBoundary log+retry, readLang via prefs.
- P1-2 Backend hardening: `Paged.Of/Cap` at every list handler; apply+test M135–M137; Uploads/Expensive limiters wired +
  429 tests; storage→503 mapping; EquipmentCenter push-down; validator-registration test; branch helper review.
- P1-3 Mesh safety: stream/span parse + SizeBytes pre-check both paths; fix storage mapping; narrow serializable scope +
  documented 409 retry.
- P1-4 PWA proof: staging MIME/TLS checks + Lighthouse + Android/iOS install + offline-shell test; maskable padding verify.
- P1-5 Perf proof: single three chunk; OverviewCards/Home fan-out aggregates; poller jitter/backoff + index confirmation;
  measured numbers only.

## P2 — medium (missing/inconsistent/state/perf/a11y gaps)
- Transform/quaternion persistence decision; extraPlanes/prefs gaps; region selection beyond triangle-pick; caps/contours
  stay absent with docs; server section vs visual clip labeling.
- useApi dedupe/cache; ShellControls 403 feedback; clipboard fallback; nested-lazy waterfall; FilterViews central codec.
- Responsive matrix (tablet/1366/1440/1600/1920) + full fa/ar/de journey matrix; manual visual/device QA.
- Orphan sweeper + retention lifecycle; redaction hardening (key-allowlist/JSON scrubber); pre-org audit console note.
- Optimistic-concurrency review (Notification.SetRead kept; others per-row).

## P3 — low (polish/docs/debt)
- Minor visual consistency; non-critical copy; maintainability splits (god services, guard centralization, parser
  dedupe already planned in P1-5); documentation touch-ups.
- Reported `ta*/mvp*/sa*/cc*` dictionary keys landing with translator review (fallbacks in place; do not machine-fill).

## Future roadmap (beyond first-10; NOT started, no fake progress)
Crown Design (11), Margin Assistant (12), and items 13–40: each needs STEP A discovery against the then-current tree
before any claim. The 03–10 adapters (`integration.ts` files) are the intended seam — reuse, don't duplicate.

## Acceptance per item
Each P0/P1 item closes only with: files changed + tests (unit/integration/E2E as applicable) green + browser/device
evidence where UI-facing + report updated from PARTIAL/NOT-VERIFIED → VERIFIED with proof. No single-number completion
claims; per-dimension scorecard rules apply.
