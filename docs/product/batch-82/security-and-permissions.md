# Batch82 — Security & Permissions

Enforcement layers (all verified by tests unless noted):

| Probe | Expected | Actual |
|---|---|---|
| anon GET list / preflight / POST | 401 | 401 ✅ |
| cross-org GET/POST/preflight | blind 404 | 404 ✅ |
| cross-org cancel (forged handoff id) | blind 404 | 404 ✅ |
| same-org foreign-case cancel | 404 (service re-checks CaseId) | covered by code path; HTTP matrix covers list/create/preflight |
| stale version (v999) | 422, nothing stored | 422 ✅ |
| unlinked asset (other case) | 404 | 404 ✅ |
| foreign task link | 404 | 404 ✅ |
| non-Accepted (Draft) case create | 409 | 409 ✅ |
| duplicate exact version | 409, single row | 409 ✅ |
| self-supersede / supersede non-active | 409/422 | service rules (unit-covered paths) |
| member without tasks.create/cancel/read | 403/Forbidden | service-level Forbidden ×4 ✅; route policies `tasks.create/cancel/tasks.read` are the HTTP enforcement (WAF+JWT suite pattern) |
| suspended org POST | 403 | 403 ✅ |
| suspended org GET | 200 | 200 ✅ |

No client-supplied orgId is trusted (path org ≠ ctx → 403 by existing
convention; service re-checks every id against ctx.OrgId + CaseId).
Blind-404 preserved. No admin bypass. No new permissions invented
(`tasks.create/cancel/read` reused — cancel reuses `tasks.cancel` by
analogy with task withdrawal).
