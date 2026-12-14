# Tenant Resource Governance

Classification: VERIFIED (current controls) | DECISION REQUIRED (any per-tenant limit)

Per resource (measurement source → enforcement → scope → failure → visibility → impact → approval):

- API requests: IP fixed-window auth-only (120/min) → `RequireAuthorization("perm:*")` + org anchor → request → 429/403 → headers + problem+json → low (generous) → Product for per-org limits.
- Asset uploads/bytes: sniff + 200MB streaming cap (global) → `LocalFileStore` → request → 422 → message + ops `degraded` accounting → medium (blocks that file only) → Product for per-org quotas.
- Processing jobs: poll/batch/attempt caps (global) + FIFO → `JobRunner`/`OutboxRelay` → tenant (none) → delayed-not-dropped + dead-letter visibility → low at lab scale → Product + evidence for fairness scheduler.
- Geometry: client-side only → n/a → n/a → n/a → none → Product if server analysis ever lands.
- Analytics exports: row caps + truncation flags → services → request → truncated (explicit) → low → Product for budgets.
- Notifications/provider/AI: no systems → n/a (do not meter what does not exist).

Security rate limits ≠ operational protection ≠ commercial entitlements ≠ billing meters — never interchanged; no quotas/pricing/overage invented; no silent blocking of valid lab work (every bound fails loudly with reason).
