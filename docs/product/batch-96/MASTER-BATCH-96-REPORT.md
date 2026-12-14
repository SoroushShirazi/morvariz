# MASTER-BATCH-96-REPORT — SaaS Productization 17.0

## 1. Boundaries
- Start/end HEAD: `bacb410` (detached); no commits/pushes/resets/clean/restore/checkout/stash/rebase.
- Dirty by design (Batch96 additive: domain + 5 services + ports + 4 stores + probe + 1 endpoint file + Program/MapSaas + DI + filters + migration M88 + Respawn + 7 backend tests + 1 mocked + 1 real E2E + Saas UI + nav + i18n + roles doc + 25 docs).
- Dev read-only (untouched); Production never touched; Test writes only via isolated Test/Test_E2E; no drops/recreates; no live infra changes.
- Ports: foreign `:5173` (17168) never touched; own `:5199/:5190` (Test) + `:5299/:5290` (E2E) verified by command line and reaped.

## 2. Architecture (verified, reused)
- Tenant = Organization (OrgId). Filters + service checks + route anchors + storage namespacing + blind-404s + tenant-pinned jobs/outbox/notifications/integrations/exports. Branches are sub-scopes.
- Control/data-plane split: data plane = customer content; control plane = registry/subscriptions/overrides/manifests/plans/meters (per-org, metadata-only). `platform.admin` is a reserved string with no capability; no cross-org endpoint exists.

## 3. Changes
- Domain `Saas/`: TenantRegistry, SaasSubscription (revisioned), EntitlementOverride, ExportManifest, lifecycle/status/feature constants, code-defined plan catalog (3 plans, 12 features, no prices).
- Application `Saas/`: TenantService (idempotent provision, suspend/reactivate on OrgStatus), SubscriptionService (revision history, transition rules, PastDue blocked), EntitlementService (plan+override evaluation, grandfathered legacy), UsageService (5 live meters, no limits), ExportService (scoped manifests, offboarding state only).
- Infrastructure: `saas` schema configs + stores + usage probe (delegates to ops store) + M88 + Respawn.
- Enforcement: `PartnerApiService` requires `api.access` entitlement on all 7 V1 reads (scope first, entitlement second); legacy orgs grandfathered (labeled), override-deny proven.
- API `MapSaas` (16 routes, `saas.read`/`saas.manage`, org-anchored, blind-404); endpoint names deduplicated (`Saas*`).
- Frontend `/org/:orgId/subscription` (4 tabs) + nav (`saas.read`) + EN/FA/AR/DE keys (2184 parity) + roles-doc `saas` row.

## 4. Executed evidence
- Backend: unit 113/113, arch 8/8, integration 559/559 (552 + 7 new); Partner 8/8 green post-enforcement.
- Frontend: tsc clean, vite build green, unit 27/27, i18n key-sets equal.
- Mocked E2E `batch96.spec.ts` 2/2 (`:5199/:5190`); real E2E `saas.spec.ts` 2/2 (`:5299/:5290`, Test_E2E migrated via `setup-e2e-db.ps1`).
- DB: M88 applied to Test (harness) + Test_E2E (script); Dev untouched.

## 5. Not executed
- No deployments, no Dev/Prod migrations, no real backups/restores, no CI runs (no service), no vuln scan, no billing provider wiring, no support-access capability, no staging/prod validation (no targets).

## 6. Unresolved / human decisions
- Commercial: plans’ prices/currency/intervals/trials/overages/discounts/renewal/cancellation; billing provider selection; MRR definition.
- Operational: staging/prod existence; backup/retention/RPO/RTO; filestore backup; vault/rotation; SLI/alerts/on-call; scan cadence; TLS posture; support staffing.

## 7. Risks
- Grandfathering (permissive pre-provisioning, labeled); `platform.admin` string-only; meters≠quotas; Ready hash caller-supplied; file-sink redaction caller-dependent; 15 GB Test DB; no CI/prod telemetry.

## 8. Next 25 engineering actions
1. Commercial owner defines plan prices/terms. 2. Billing provider decision. 3. Adapter per Batch93 conventions. 4. PastDue/dunning policy. 5. Quota policy + race-safe enforcement. 6. Default-deny migration (remove grandfathering). 7. Support-access threat model (if ever). 8. Cross-org ops view decision (likely never). 9. Export content job for large blobs. 10. Retention/legal-hold workflow. 11. Staging provisioning. 12. Prod ownership. 13. Backup/retention/RPO/RTO. 14. Filestore backup. 15. Vault + rotation. 16. SLI/SLO + instrumentation. 17. Alerting + on-call. 18. Vuln scanning. 19. TLS/reverse-proxy. 20. Log retention. 21–25. No invented availability, pricing, or silent mass operations — explicitly out of scope.

## Readiness
- **Development-only** (tenant-isolation verified in isolated tests; internal SaaS-review candidate). Not staging/production: no deployment, backup/restore proof, monitoring, billing, legal/commercial sign-off or human approvals.
