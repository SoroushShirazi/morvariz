# Feature 41 — SCREENSHOTS.md

Genuine runtime captures (isolated E2E Test DB, synthetic data) under
`docs/features/feature-41-customer-success-intelligence/evidence/`:

| File | Proves |
|---|---|
| cs-dashboard-en.png | EN desktop workspace: KPIs (orders/interactions/satisfaction/complaints/quality/delays/retention/segments/data-quality), weekly trend, clinics table, follow-ups |
| cs-drilldown-en.png | Clinic profile: segment pill, contributing records, weekly bars, segment history |
| cs-empty-fa.png | Persian RTL empty state on a fresh org (no clinics) |
| cs-mobile-fa.png | 390px mobile RTL, no horizontal overflow |
| cs-forbidden-en.png | Clinic user hitting the route directly sees the authorized error state — no internal data |

Not captured (blocked by environment, documented): historical/large-volume
performance charting (no production-scale fixture), multi-year cohort view
(history shorter than the feature's existence).
