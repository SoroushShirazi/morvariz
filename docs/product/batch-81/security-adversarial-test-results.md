# Batch81 — Security Adversarial Test Results

Executed (`StudioEndpointsTests`, isolated Test DB, real WAF+JWT):

| # | Probe | Expected | Actual |
|---|---|---|---|
| 1 | anon GET/POST measurements | 401 | 401 ✅ |
| 2 | cross-org GET/POST (valid token, foreign case) | blind 404, no oracle | 404 ✅ |
| 3 | same-org foreign-case assetId on POST | 404 | 404 ✅ |
| 4 | same-org foreign-case assetId on GET list | 404 | 404 ✅ (added Batch81) |
| 5 | degenerate (identical) points | 422, nothing stored | 422 ✅ |
| 6 | suspended org POST | 403 | 403 ✅ |
| 7 | suspended org GET | 200 (reads preserved) | 200 ✅ |

Reused evidence (suites green, not re-run individually): file
upload sniffing/type spoof rejection, traversal sanitization,
cross-org download blindness, version-chain guards, portal clinic
scoping, suspended-org write blocks across services.

Findings while testing (test-only, product correct):
- Stale Bearer on POST /auth/login → 401 (no token issuance to an
  already-authenticated call). Documented; no change.
- `FindAsync` misses rows hidden by global query filters; established
  `IgnoreQueryFilters` pattern used.

No new vulnerabilities found. No permission model changes made.
Blind-404 contract preserved everywhere probed.
