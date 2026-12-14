# Batch80 — Security & Tenant Review

## New Batch80 evidence

`StudioEndpointsTests` (HTTP-level, real WAF + JWT + route policies):

- Anonymous GET/POST measurements → 401.
- Cross-org GET/POST (valid token, foreign case) → blind 404 (no
  existence oracle, no data).
- Foreign-asset (same org, other case) POST → 404 (case-scoped links).
- Degenerate points POST → 422, nothing stored.
- Suspended org: POST → 403; GET → 200 (reads preserved).

## Reused verified posture (unchanged, suites green)

- Endpoint permissions: measurements `design.read`/`design.upload`;
  files `assets.read/upload/download/delete`; case scoping + blind 404s
  everywhere; suspended-org write blocks with read preservation.
- Upload hardening: allowlist + sniffing + 200MB cap + traversal-proof
  keys + sanitized filenames + version-chain guards.
- Portal: separate clinic-scoped file surface; no cross-clinic access.
- QA finding during Batch80: stale Bearer on /auth/login → 401
  (anonymous endpoint rejects authenticated calls). Test-only impact;
  product behavior unchanged and arguably correct (no session fixation
  via token-bearing login). Documented, not "fixed".
- QA finding: `FindAsync` misses rows under global query filters in
  tests — established `IgnoreQueryFilters` pattern used (not a product
  issue).

## Frontend authorization posture

- Studio never trusts URL params for auth: every payload comes from an
  org/case-scoped endpoint; unknown/inaccessible ids surface errors.
- Deep links carry identity only (`?caseId=&assetId=`); permission
  failures degrade to error states, never partial data.
- No new permissions introduced; no admin bypass; portal boundaries
  untouched.
