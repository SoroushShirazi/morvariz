# Feature 46 — Integration Logs (`IntegrationActivity`)

Operational diagnostics. Explicitly NOT audit (Feature 47 owns audit).
Source: `Domain/Integration/IntegrationActivity.cs`,
`Application/Integration/IntegrationActivityService.cs`.

## Kinds (13, `IntegrationActivityKinds.All`)

`api-request`, `auth-failure`, `scope-denied`, `rate-limited`,
`credential-issued`, `credential-revoked`, `credential-rotated`,
`delivery-dispatched`, `delivery-failed`, `webhook-subscribed`,
`webhook-disabled`, `partner-suspended`, `partner-reinstated`.

## Recorded fields

`ActivityId`, `OrgId`, `PartnerId?`, `CredentialId?`, `Kind`,
`Endpoint` (route path, truncated 200), `Method`, `Outcome`
(`ok`/`denied`/etc.), `HttpStatus?`, `DurationMs?`, `ErrorCategory?`
(e.g. `auth-failed`, `scope-denied`, `rate-limited`), `CorrelationId`,
`CreatedAtUtc`.

## Redaction by construction

- The record has no columns for secrets, headers, bodies, or patient data.
- Writers pass only identifiers/outcomes; raw keys never enter this path.
- Rate-limit logging reads at most the 12-char key prefix to resolve
  the credential; the secret itself is never logged.

## Search

Endpoint: `GET /api/v1/orgs/{orgId}/partners/activity`
(`perm:partners.read`). Filters: `partnerId?`, `kind?`, `outcome?`,
`from?`, `to?`, `cap` (clamped 1–500, default 100). UI exposes the
same filters on the Activity tab.

## Retention

- Worker pass prunes rows older than `PartnerWebhookOptions.
  ActivityRetentionDays` (default 90d), capped per pass.
- Writes are best-effort in their own scope; logging never breaks
  traffic and never joins the caller's transaction.

## Scoping

- All reads org-pinned (`ctx.OrgId`); partner filter is optional within
  the org. Cross-org reads return 403, never data.
- Distinguished from delivery history (per-attempt HTTP rows on
  `WebhookDelivery`) and from audit (who-did-what compliance trail).
