# Batch85 — Feature Completion Matrix

| ID | Capability | Status | Evidence |
|---|---|---|---|
| KB-01 | Manufacturer identity (name/trading/country/site/support/id/active) | ✅ Implemented + verified | 15 backend facts; mocked + real UI |
| KB-02 | Product directory + internal-item mapping | ✅ Implemented + verified | link/forge/404 tests; products tab |
| KB-03 | Controlled documents (types, status, access) | ✅ Implemented + verified | lifecycle tests; docs tab + detail |
| KB-04 | Revisions preserved + current pointer + hashes | ✅ Implemented + verified | 2-revision history test; real E2E |
| KB-05 | Verification distinct from upload; gates approval/release | ✅ Implemented + verified | Unverified-blocks-approval test |
| KB-06 | Procedure steps per revision, frozen on release | ✅ Implemented + verified | set/replace/freeze tests |
| KB-07 | Links to inventory/equipment/catalog/procedure docs | ✅ Implemented + verified | dedupe/forge/remove tests |
| KB-08 | Search (server, bounded, deterministic, permission-aware) | ✅ Implemented + verified | tenant/order/restricted tests |
| KB-09 | Verification queue | ✅ Implemented + verified | queue test path; UI tab |
| KB-10 | Contextual links (inventory + equipment) | ✅ Implemented + verified | context tests; 2 real E2E |
| KB-11 | Deterministic advisor (search + context with sources) | ✅ Implemented + verified | source-ref + gap-note tests |
| KB-12 | No invented specs / no compatibility engine | ✅ Held | audit: zero tolerance/compat tables |
| KB-13 | i18n EN/FA/AR/DE + RTL/LTR | ✅ EN verified, structure ×4 | mocked + real EN |
| KB-14 | Training acknowledgment / HR | ⏭ Deferred (human decision) | rationale doc |
| KB-15 | Scraping/vendor SDKs/QR/AI-clinical | ⏭ Blocked (external) | blocker docs |

Legend: ✅ done+green · ⏭ consciously not built (reason recorded).
