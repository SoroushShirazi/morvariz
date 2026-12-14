# Batch73 — Kestrel 401 Investigation (T3)

## Question
Batch58: standalone Kestrel (Production AND Development), valid login tokens,
`GET /orgs/{id}` → 401 `authentication.failed`, contradicting ApiFactory wire
coverage. Batch64: UNEXPECTED FAILURE CONFIRMED, layer undetermined (transcript
lacks any selection-flow/token-shape record). Batch65: regression tests lock
memberless-401 / bound-200 (`AuthMembershipScopeTests`).

## Reproduction (this batch, current tree, Test DB, synthetic user)
Script: `scripts/b73-kestrel-repro.ps1` against standalone Kestrel on `:5199`
(Test DB, dev-only keys), run in Development (dev-inbox needed for confirm).

Results (2026-11-04, exact output):
- REGISTER ok; CONFIRM ok.
- LOGIN1 (fresh, zero memberships): `requiresSelection=True`, token 300 chars
  (memberless shape — Batch63's 300-vs-781 signature reproduced).
- Memberless `GET /orgs/{0000…}` → **401** `authentication.failed`
  problem+json (Batch63 mechanism reproduced exactly on this machine/tree).
- `POST /orgs` (memberless) → 201.
- LOGIN2 with `organizationId`: `requiresSelection=False`, token 809 chars
  (bound shape: membership_id/org/perms/mv claims).
- Bound `GET /orgs/{id}` → **200** (`legalName=K73 Lab`).

## Analysis
The pipeline behaves exactly per contract: memberless tokens 401 everywhere
except `[AllowMemberless]` org creation; bound tokens 200. Middleware order
(`UseAuthentication → MembershipScope → UseAuthorization`, Program.cs:261-263)
plus `ProblemAuthResultHandler` (Challenged → 401) means a 401 on an org route
proves JwtBearer yielded no identity — consistent with a memberless token, not
with a permission/data defect (those surface as 403+).

## Conclusion
- **No product defect found → no code fix** (per Batch73 policy and Batch65 precedent).
- The Batch58 instance itself stays historically UNDETERMINED: its transcript
  records a membership row but no selection-flow/token-shape evidence, and the
  retained scratch DB must not be re-contacted. What IS proven on the current
  tree: the exact 401 signature reproduces only via the by-design memberless
  path, and the bound path returns 200 standalone.
- Residual risk (honest): a fresh-scratch rerun with JwtBearer event logging
  was not performed (would need a scratch DB pair + retained-artifact contact —
  out of scope). If the anomaly ever recurs with a proven-bound token, enable
  `JwtBearerEvents` logging in Development and capture the event output before
  any code change.
- Regression cover holding the line: `AuthMembershipScopeTests`
  (memberless 401 / bound 200), `M04ApiTests.HttpCycle_…`, `M36CookieSessionTests`
  (6 JWT negative matrix), all green in this batch's full run.
