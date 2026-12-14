# Implementation Changelog

Classification: IMPLEMENTED | VERIFIED | FIXED

## Code changes (Batch 49 only; Batches 20–48 preserved intact)

- FIXED (P3) — `src/DentalLab.Api/Middleware/SecurityHeadersMiddleware.cs`: added `Cache-Control: no-store, max-age=0` + `Pragma: no-cache` for all middleware-passed responses (API + errors + SPA fallback; static bundles served pre-routing unaffected; zero `ResponseCache/ETag` usage verified). Extends the header set asserted by `SecurityHeadersTests`.
- ADDED — `tests/DentalLab.IntegrationTests/SecurityAssuranceTests.cs` (6 tests): no-store on `/info`/404/422, login anti-enumeration (identical `authentication.failed`), staff MIME-spoof 422 + traversal-name sanitize, cross-org file download blind-404.
- No other production code changed. No migrations. No business-policy changes. No weakened controls.

## Docs added

`docs/security/batch-49/`: baseline + 16 review/inventory docs + findings register + test-evidence + implementation-changelog + decisions-required + final-report (23 files).

## Not changed (decision-gated, documented only)

Portal write-under-read perm, AV scanner, CSP/HSTS, per-org quotas, SSO/SCIM, residency, retention/purge, SaaS billing, backup mechanism — all in `decisions-required.md`. No commits/pushes, no deletions, no destructive Git. Dev DB untouched.
