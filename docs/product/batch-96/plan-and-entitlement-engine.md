# Plan & Entitlement Engine (Batch96)

- Plan catalog is code (`SaasPlanCatalog`): starter (studio, asset.library, quality, api.access, webhooks), growth (+enterprise.branches, analytics.advanced, reporting.advanced, workforce), enterprise (all 12 features). No prices, no currency, no intervals — commercial terms stay unconfigured.
- Features (`SaasFeatureKeys`, 12): studio, asset.library, studio.3d.advanced, enterprise.branches, inventory.multiwarehouse, analytics.advanced, connectors.cadcam, api.access, webhooks, quality, workforce, reporting.advanced.
- Evaluation order: unknown feature → deny; valid unexpired override → allow/deny with reason; no subscription → allow (legacy grandfathering, reason recorded); Cancelled/Expired → deny; plan lookup → allow iff feature listed. `EvaluateAllAsync` returns all 12 with source+reason.
- Enforcement: `PartnerApiService` requires `api.access` on every V1 read (scope check first, entitlement second); denial is `forbidden` (test: override-deny gates partner API). Permission still required separately: entitlement ≠ authorization — both must pass.
- Graceful degradation: denial never deletes/hides history; UI shows plan-locked explanations; read-only history preserved where policy allows.
