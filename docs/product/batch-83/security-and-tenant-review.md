# Batch83 — Security & Tenant Review

New surface, same conventions (verified by `OperationsOverviewTests` 7/7):

| Probe | Expected | Actual |
|---|---|---|
| anon overview / metrics / workbench items | 401 | 401 ✅ |
| cross-org overview | blind 404 | 404 ✅ |
| cross-org metrics (org mismatch) | 403 | 403 ✅ |
| cross-org incoming queue | 200 empty (never leaks) | empty ✅ |
| limited ctx (`cases.read` only) | sections unavailable, no data | finance/tickets/quality/production/assets in `unavailable` ✅ |
| suspended org overview | reads 200, all actions disallowed | `writesBlocked` + all `allowed:false` ✅ |
| workbench buckets without `tasks.read` | Forbidden | service-level Forbidden ✅ (route inherits) |

No client orgId trust (path org must equal ctx). No new permissions
(`cases.read/tasks.read/finance.read/quality.read/support.manage` reused).
Portal boundary untouched (no internal data added to portal routes).
No global search endpoint invented (federated palette preserved).
Blind-404 preserved for foreign cases.
