# Full Product Inventory (QA view)

Canonical inventory: `docs/product/FEATURE_INVENTORY.md` (Wave 0, verified). This file is its QA companion: what each area needs for sign-off.

| Area | Inventory ref | QA need | Status |
|---|---|---|---|
| Entry/auth (9 routes) | FEATURE_INVENTORY §2 | Desktop+mobile × fa/en/ar/de + touched validation + session resume | VERIFIED subset; matrix completing in suite |
| Workspace + 70 org routes | ROUTE_AND_SCREEN_MATRIX | 5 states × viewport matrix × 4 locales | IN_PROGRESS (full suite) |
| Dentist portal | Portal shell + ~30 portal endpoints | Scoped-user journeys + blind-404 checks | PRIOR green; re-run in suite |
| Copilot + AI | providers, grounded composition, fallback | Provider failure/timeout/invalid-output tests; no-leak tests | Live fa/en VERIFIED; failure-matrix open |
| Automation engine | 7 triggers/2 actions/4 templates + builder + blueprint | Execution + approval + idempotency e2e | Blueprint spec green; engine e2e in suite |
| Finance/inventory/equipment | Modules exist | Transactional + idempotency tests | IN_PROGRESS (suite) |
| Learning system | Does NOT exist beyond hints | Designed in ecosystem docs; build per P2 | NOT_STARTED |
| Patient domain | Does NOT exist (verified absent) | Design first (done), then Wave 2+ | NOT_STARTED |

Counts: 89 routes · 67 endpoint files (~905 mappings) · 82 domain files · 126 migrations · 4683 i18n keys ×4 · 120 e2e specs · Unit 571 + Integration 843 green.
