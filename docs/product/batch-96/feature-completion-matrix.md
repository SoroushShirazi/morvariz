# Feature Completion Matrix (Batch96 — actual)

| Requirement | State | Evidence |
|---|---|---|
| OrgId authoritative tenant | Done | Registry keyed by OrgId; no alternate identity |
| Isolation preserved | Done | Filters + blind-404 + cross-org tests |
| No registry-as-identity | Done | Registry references org; Get 404s without row |
| Idempotent provisioning | Done | Ensure returns survivor; test asserts revision stable |
| Subscription ≠ clinic invoicing | Done | Separate tables/concepts; no amounts anywhere |
| Entitlements enforced backend | Done | PartnerApiService gates api.access; denial tested |
| Permission ≠ entitlement | Done | Both checked; UI explains; override never grants perm |
| Precise usage definitions | Done | 5 meters with unit/source/rule; test asserts |
| Billing real-or-blocked | Done | Blocked: no provider, PastDue rejected, no adapter |
| No invented prices/limits | Done | Catalog features-only; usage reports-only |
| Suspension preserves data | Done | Reads ok, writes forbidden, reactivation tested |
| Controlled reactivation | Done | saas.manage + audit; archived rejected |
| Scoped export | Done | Allowlisted scopes, org-pinned, blind-404 |
| No auto-delete offboarding | Done | Offboarding flips state only; no delete path |
| Constrained support | Done | No cross-tenant capability exists |
| Jobs/storage tenant-safe | Done | TenantId pinned; probe delegates to ops store |
| No platform-admin bypass | Done | No cross-org endpoint; string grants nothing |
| Tests green | Done | 559 backend + 27 unit + tsc + build + 2 mocked + 2 real |
| Launch deps documented | Done | Staging/prod unprovisioned; blockers listed |
| No fake SaaS readiness | Done | Classification below: development-only |
