# Batch73 — Security Regression Results (T9 + T7)

## New (this batch)
- `Batch73ResilienceSecurityTests.Batch72_Search_Params_Are_Blind_And_Gated_Cross_Org`
  (ApiFactory HTTP): foreign org path with Batch72 params
  (`members?q&status`, `tickets?q`, `invoices?number`, `audit?actor…`) → **403**
  on all four; same-org `q` honored (1 hit / 0 on miss); anonymous → 401.
  Closes the Batch72 cross-org gap for the new query contracts.
- `Batch73ResilienceSecurityTests.Unknown_Route_Returns_Problem_Json_404`:
  `GET /api/v1/no-such-route-b73` → 404 + `application/problem+json` +
  `code=not-found` (proves `NotFoundProblemMiddleware`, previously untested).
- `ProblemFactoryTests`: +401/+403/+429 theory rows — all 9 codes mapped by
  EXECUTING the real `IResult` (was 6; 429/401/403 unproven before).

## Reused (all green in this batch's full run)
- Cross-org blind-404s (members/cases/files/invoices/tasks/comments/assets),
  path-org-mismatch 403s, suspended-member 401s, suspended-org write blocks
  with read preservation, permission-gated 403s, least-privilege routing,
  invite ceilings, OTP non-enumeration, login non-enumeration, antiforgery 422s,
  rate-limit 429s with `Retry-After` + problem contract.

## Privacy scenarios (Batch74 §16 list — status after Batch73)
1. Clinic A cannot see clinic B's cases — proven (tenant-isolation suites).
2. Cross-org file access — blind 404 proven (`CrossOrg_File_Download_Is_Blind_404`).
3. Asset-ID tampering — tenant check proven (`Search_Endpoint_Enforces_Auth_And_Tenant`).
4. Staff notes hidden from portal — architecture: portal endpoints are separate
   (`/portal/*`) with clinic-scoped stores; no test asserts note-body absence
   field-by-field — partial (noted for Batch74).
5. Internal QC hidden — same: separate portal contracts; field-level proof partial.
6. Finance hidden without permission — `finance.read` gating proven; portal
   finance surface does not exist.
7. Governance hidden — `nav-scope` + 403 suites proven.
8. Stale approval links — version binding enforced server-side (design suites).
9. Invite expiry/revocation — proven (invitation suites + mocked revoke test).
10. Suspended org writes blocked — proven across 6+ suites.
11. Portal notification leakage — no portal notification events exist; nothing to leak (deferred by design).
12. Export field safety — CSV exports built from authorized list shapes; no
    dedicated field-absence test — partial.

## Not claimed
Field-by-field absence proofs for 4 and 12; multi-instance security behavior;
production parity. Human sign-off for release remains separate (see
release-readiness.md).
