# Enterprise Integration Isolation

Classification: VERIFIED | PROPOSED

## Scoping (VERIFIED — credentials are global, not per-org)

- M41 is Dentist Portal Scope, NOT an integration platform. No `Webhook|Scanner|ScanGate` entities. `IntegrationEvent*` is the internal outbox/handler registry, not external webhooks.
- `IFileStore` singleton (one `RootPath/MaxBytes/allowlist`); `IUserTokenSender/ISmsSender` resolved by `ASPNETCORE_ENVIRONMENT + Sms:Provider` (dev file, test in-memory, else fail-closed `DisabledSmsSender`); `IInvoicePdfRenderer` local SkiaSharp (global fonts/margins). No per-org provider credentials, webhook secrets, storage locations, scanner/device connections, or comms accounts exist.
- Dead strings only: `integrations.read|manage|revoke|imports.execute|webhooks.manage` — zero endpoint/service usage.

## Isolation guarantees that hold today

Tenant file keys (`{tenantId}/…` + traversal-proof `TryResolve`), per-org `StorageKey` uniqueness, fail-closed SMS (no silent delivery), dev inboxes gitignored, no secrets in source (only `Test`-only inbox + `test-only` sign/pepper keys in `TestInfrastructure`).

## If integrations are ever built (PROPOSED)

Per-org (or per-clinic/device where justified) credential rows: `OrgId` + filter + `branches.manage`-grade perm, encrypted at rest via platform key management (EXTERNAL decision), rotation/disable/recovery runbooks, per-credential audit (`integration.*`), per-org disable without cross-org effect. No new live provider accounts, no secret commits, no SSO/SCIM contracts invented.
