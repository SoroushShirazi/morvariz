# API Review — methodical endpoint audit (in progress)

## Method (same for every endpoint file)

For each `MapGet/Post/Put/Delete` in `src/DentalLab.Api/Endpoints/*`: route,
auth (`RequireAuthorization` + which policy / `AllowAnonymous` / `AllowMemberless`),
validation filter, tenant check (`Ctx` + org match / blind 404), response contract,
error mapping. Automated assist: QA subagent audit (dead markers, missing auth,
missing validation, orgId-without-check) — findings land here on completion.

## Verified baseline (2026-11-15)

- Auth group: bearer + cookies + antiforgery + rate limits; memberless gate works
  on installed build (first-org 201) and isolated stack (seedOrg green in suite).
- POST `/api/v1/orgs/` matches with and without trailing slash; earlier 404s were
  pre-migration empty-DB artifacts, recorded here to prevent re-investigation.
- `dotnet <dll>` vs `dotnet run` anomaly: same build behaves identically under the
  repo's documented path (`dotnet run`, used by start-e2e-stack). Direct-dll
  invocation differences are environmental; stacks use repo scripts only.

## Tenant-isolation spot checks (queued for this pass)

POST/GET with foreign orgId, wrong-tenant membership token, expired/revoked
tokens, unauthenticated calls to each group — expected: 401/403/404 with blind
responses, no data. Results recorded in E2E_WORKFLOW_RESULTS.md.
