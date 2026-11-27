# Baseline & SaaS Readiness Audit (Batch96 Phase 0)

- HEAD `bacb410` detached; tree dirty by design (Batch84–95 preserved); only foreign `:5173` (17168) listening at start.
- Reconciled: Batch59 staging/deployment (no staging/prod evidence — still unprovisioned), Batch88 org/branch model (OrgId==tenant, branches sub-scopes), Batch92 governance/privacy (evidence, no certification), Batch93 partner API (scope-enforced, no live dispatch), Batch95 ops readiness (no prod, scratch-only restore, no CI service).
- Organization: `Organization{OrgId,LegalName,Status,TimeZone,OwnerMembershipId}`; `OrgStatus{Active,Suspended,Archived}`; suspend blocks writes via `EnsureWritableAsync`, reads preserved. No org delete/archival endpoint; archival only by direct row state in tests.
- No subscription/plan/entitlement/billing entities existed before Batch96 (grep clean). `subscription.view`/`billing.manage` permission strings existed but unused by services; `platform.admin` exists as a string, never an effective superuser (documented, not activated).
- Auth: JWT bearer + membership middleware; tenant from membership, never from client tenant selectors. Global query filters on ~100+ tenant roots; file storage org-namespaced; outbox/jobs carry TenantId; notifications recipient-pinned; exports audited per-org.
- Dev read-only; Test writes only via isolated infra; no drops/recreates; no live infra changes.
