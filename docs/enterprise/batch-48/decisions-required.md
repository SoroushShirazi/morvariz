# Decisions Required

Classification: DECISION REQUIRED | PROPOSED | EXTERNAL

## Product

1. Enterprise group model (parent org, shared admin, consolidated reporting, org policies, delegated cross-org access): approve domain model + ownership + migration + tests, or explicitly reject. Current state UNSUPPORTED by design.
2. Multi-location depth (site-scoped teams/equipment/work-centers/inventory/reporting): approve field-vs-entity modeling per need, or defer.
3. Organization configuration catalogs (QC templates, task types, departments, workflow settings, notification prefs): approve per-domain proposals; no generic engine.
4. Resource controls (per-org quotas, rate limits, queue fairness): approve resource-by-resource with measurement + failure behavior; never price-based without Finance.
5. Cross-org analytics: approve group entity + explicit grant before any aggregation build.

## Commercial / Finance / Legal (EXTERNAL where noted)

6. SaaS subscription/entitlement model (Batch 45 still Planned): plans, trials, lifecycle, admin visibility — Product + Finance.
7. Group billing / shared pools / discounts / subsidiary financial control: separate Product + Finance approval; default is org-specific.
8. Retention/destruction + org-closure/export policy: Legal approval before any deletion path.
9. Data residency, SSO/SCIM, compliance certifications (ISO/SOC 2/HIPAA/GDPR): EXTERNAL decisions; do not invent contracts or claims.
10. Backup/restore RPO/RTO owner + phase-509 drill: platform + Product.

## Technical (PROPOSED)

11. Seeded multi-org load fixture + concurrency scenarios on Test infra (no new infra to "demonstrate scale").
12. Per-org ops rollup iteration (reuse `OpsService` per org) + dead-letter triage runbook.
13. Per-credential integration isolation design when a real provider is approved.
