# Feature 46 — Partner Isolation

Rule: tenant identity always derives from the credential/server context,
never from client-supplied ids.

## Dimensions

- Platform: partner v1 group (`/api/v1/partner/v1`) is API-key only;
  management group (`/api/v1/orgs/...`) is membership-JWT only.
- Org: every service call takes `ctx.OrgId`; `ctx.OrgId != route orgId`
  → `403`. Credential lookup org-pinned (blind-404 cross-org).
- Branch: respected via `MembershipContext` where present; partner API
  aggregates are filtered to the credential's org (no branch-escalation).
- Partner: `PartnerContext(OrgId, PartnerId, CredentialId, Scopes)` binds
  all reads; one partner cannot read another's credentials/subs/deliveries.
- Credential: hash-only (`SHA-256` + 12-char prefix index), constant-time
  compare; revoked/expired/suspended → deny with `ResolvedCredential`
  identity for redacted logging only.
- Subscription/delivery: fan-out and detail endpoints re-check org +
  subscription ownership; replay keeps the same `EventId` (idempotent).
- Logs: `IntegrationActivity` reads org-pinned; unknown keys log nothing.

## Trusted context

- `PartnerAuth.ResolveWithIdentityAsync` returns `PartnerContext` used by
  `PartnerApiService` for every aggregate query. Client `orgId` params
  are ignored for authorization.
- Background worker (`WebhookDeliveryWorker`) loads each due delivery's
  org row and processes it under that org scope (no ambient org).

## Blind-404

- Cross-org / cross-partner credential, subscription, or delivery reads
  return `404 not-found`, not `403`, so existence is not leaked.

## Negative tests

- Cross-partner read denied; cross-org read blind-404; cross-branch
  aggregate excluded; replayed/rotated-key auth denied; rate-limit
  partition does not leak prefix; cache (if any) keyed by org+partner.
