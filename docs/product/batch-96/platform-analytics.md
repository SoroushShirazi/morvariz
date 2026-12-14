# Platform Analytics (Batch96 — metadata only)

- Permitted (per-org, no customer content): tenant count = 1 by construction (the caller’s org), subscription state/history, enabled features (entitlement list), metered usage (5 meters), provisioning state, integration activity counts (existing partner/delivery lists), support ticket counts (existing), onboarding progress (registry + subscription + meters).
- Forbidden: reading case/prescription content for aggregates, exposing one tenant in another’s metrics, MRR/revenue (no amounts, no provider, no accounting definition — never computed), churn/retention inference, cross-tenant rollups.
- Every figure traces to a meter/endpoint with unit + source + window (see usage-metering). No new analytics tables; no cache of aggregates.
