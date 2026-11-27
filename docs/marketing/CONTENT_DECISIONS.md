# Content Decisions (public copy)

Each decision: what changed/kept, why (registry ID), e2e impact.

## Changed (stale or vague claims fixed)

1. **PLY status everywhere** (`intNote`, `faq2A`, `j4Body`, `sc3Body`, integrations table row → Available): backend allowlist + SniffPly + integration test + Studio parse/render proof (2026-10-24). Registry: C-FILE-02/03 VERIFIED_LIVE. E2E: no pinned old wording; safe.
2. **Copy inventory + positioning + funnel + art direction + research log**: new docs under `docs/marketing/` (this batch). No e2e impact.

## Kept deliberately (already specific and honest)

- Hero title/sub, demo case board copy incl. `Case C-2026-0142` + "Demo preview" + SAMPLE disclaimer (pinned by landing.spec; rewriting would churn tests for zero buyer gain).
- FAQ Q&A (all five answers deny-or-qualify correctly; C-GLB-01, portal, AI, certs). FAQPage JSON-LD mirrors them verbatim — single source, no drift.
- AI section (live rules vs concept previews, "No model connected"), security section (specific controls, no cert claims), outcomes (qualitative, verifiable), roles (portal marked planned), footer honesty note.
- `intNote`'s "logo ≠ support" line, `tourSub`'s "previews are illustrative" line.

## Omitted on purpose (no fabrication)

Public pricing/tiers/trials, sales contact, demo booking, support mailbox, phone/address, social profiles, Terms/Privacy pages (none exist), customer logos/testimonials/stats, certifications, review/rating schema, offers schema, canonical domain, sitemap (single public route; auth routes must never be indexed), hreflang (no locale URLs), email/SMS provider claims, carrier live tracking, AI capabilities beyond rules, CAD/segmentation/occlusion, dentist portal, offline/PWA install claims beyond manifest reality.

## Open commercial decisions (BLOCKED, not invented)

Absolute production URL for OG/canonical (deployment unknown); public pricing policy; support mailbox/SLA; breadcrumb for portal dentists (G06 design exists, no build); notification provider; AI provider.
