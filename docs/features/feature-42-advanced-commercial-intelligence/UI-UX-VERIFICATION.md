# Feature 42 — UI/UX Verification

## Surface

`/org/{orgId}/commercial` — a single coherent workspace (`CommercialPage`) with eleven tabs (Overview, Pricing rules, Contracts, Discounts, Negotiated pricing, Price changes, Approvals, Approval rules, Price-list assignments, Price history, Evaluate & simulate). Nav entry "Advanced Commercial Intelligence" lives in the Commercial group and is gated by `pricing.read`. The legacy `Catalog` and `Price lists` pages remain the catalog/price-list surfaces and are linked conceptually (no duplicate subsystems).

## Verified workflows (browser, real backend)

- Overview: real counts (rules/contracts/discounts/negotiations/approvals/changes/assignments) from the authorized APIs.
- Pricing rules: create + archive round-trip.
- Contracts: create → activate → per-item terms → amendment version history.
- Negotiated pricing: propose → submit (auto-approve) → visible deviation vs current price.
- Price changes: create with lines → submit → apply; old→new per line rendered.
- Evaluate & simulate: authoritative quote with the full calculation breakdown (base/rule/discount/total steps), plus non-persistent simulation.
- Persian RTL: full workspace verified in `fa` (numbers tnum, layout RTL).
- Permission and cross-org failures: error states, nav gating.

## Screenshots (genuine Playwright captures, asserted state before each shot)

`evidence/`:
- `commercial-overview-en.png` — EN overview with seeded counts.
- `commercial-rules-en.png` — rules list.
- `commercial-contracts-en.png` — contracts list.
- `commercial-negotiations-en.png` — approved negotiation with deviation.
- `commercial-changes-en.png` — applied price change.
- `commercial-evaluate-en.png` — evaluation breakdown (negotiated → rule → discount).
- `commercial-evaluate-fa.png` — Persian RTL evaluation.
- `commercial-mobile-fa.png` — 390 px viewport, Persian.

## Accessibility & responsiveness

Semantic fields/labels/buttons, `aria-expanded` disclosure lists, keyboard-focusable rows (min 44 px targets), `tnum` tabular numerals for money/quantities, `dir` handled by the shared shell for fa/ar. Tables degrade to responsive cards; no hover-only actions. Loading/empty/error states on every tab (Skeleton/Empty/ErrorBox).

## Known visual issues

None blocking. The workspace uses progressive disclosure (per-tab sections) rather than a single oversized form; dense lists wrap on small viewports.
