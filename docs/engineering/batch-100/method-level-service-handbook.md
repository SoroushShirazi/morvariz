# Method-Level Service Handbook (Batch100 — exemplar traces, full inventory in §C)

Exemplar — `SaasTenantService.EnsureProvisionedAsync(ctx, displayName?, ct)`: why — idempotent tenant bootstrap; called by POST `saas/tenant/provision` (perm `saas.manage`); reads Organization + registry + subscriptions; writes registry row + Draft subscription (single UoW); errors Validation/Conflict/Forbidden/NotFound; tests: `SaasPlatformTests.Provisioning_Is_Idempotent`.
Exemplar — `PartnerApiService.ListClinicsAsync(pctx, ct)`: why — scoped partner reads; called by GET `partner/v1/clinics`; checks scope THEN entitlement `api.access`; reads Clinic/Dentist stores; read-only; tests: `PartnerPlatformTests.Scope_Is_Enforced` + SaaS denial test.
Exemplar — `MembershipService.AcceptAsync(token, user, pw, ct)`: why — invitation redemption; race-safe via RowVersion conflict → Conflict (see B97-FLAKE-01); writes membership+roles(+portal scope); tests: M04 race suite.
Pattern for all significant methods: purpose/inputs/outputs/rules/callers/reads/writes/side-effects/errors/tests — see module docs + reconciliation catalogs for the per-batch remainder (no invented behavior).
