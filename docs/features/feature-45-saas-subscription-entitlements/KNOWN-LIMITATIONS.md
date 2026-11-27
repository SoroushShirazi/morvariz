# Feature 45 — Known Limitations

## 1. Sandbox billing only (no live provider)

No payment-provider credentials or live adapter exist in the repository, and no real
charge was made. `SandboxBillingProvider` implements the full contract and HMAC webhook
semantics deterministically. Production requires: a real adapter (provider SDK/API),
provider-side idempotency, TLS webhook endpoint, secret rotation, and reconciliation.
Until then, checkout is labelled sandbox and must not be presented as real payment.

## 2. No invoices, tax, refunds or partial payments

The canonical remaining-work list does not require an invoice engine, and inventing tax
rules or legal invoice numbering would be unsafe. Payment records are settlement rows, not
invoices. Revenue is contracted/collected only, explicitly **not recognized revenue**.
Refunds/reversals and credit notes are not implemented.

## 3. Storage quota is measured, not hard-enforced

Member seats and branches are hard-enforced (including concurrency). Storage bytes are
measured, shown against the plan limit, and returned in the quota snapshot, but the file
upload path is not wrapped in the quota guard. A production implementation needs the same
serializable/app-lock guard around the upload write (and a decision about concurrent
uploads).

## 4. Price administration notes

Publishing creates an immutable row; the previous open window for the same
(plan, interval, currency) is closed automatically, so at most one row is effective at
any instant. There is still no UI/API to retire a price without replacement or to delete
a mistaken row (immutable history is intentional). Operators should publish corrections
as new effective rows rather than editing history.

## 5. Platform tenant actions in the UI

The platform API exposes suspend/reactivate/subscription-change/override actions per
tenant (`/platform/saas/tenants/{orgId}/...`). The Platform tab currently surfaces
overview, approvals, price publishing and the billing-event inbox; per-tenant suspend
and override buttons are API-only so far. Provisioning remains self-service for an
existing organization (`saas.manage`).

## 6. Dunning has no live payment retry

The monitor advances PastDue → retry-grace → Suspended at the configured cap. Because no
provider is configured, it does not attempt a new charge; a live adapter must implement
provider retries and out-of-order settlement handling.

## 7. Test-only operator domain

`Saas:Platform:DevEmailDomain` (e.g. `lab.test`) exists for integration/E2E environments.
It must be empty in production. This is configuration, not a database role; a mistaken
deployment value would widen the vendor plane to that e-mail domain.

## 8. Configuration secrets

The webhook secret is read from configuration (`Saas:Billing:WebhookSecret`). A deployment
must supply it from a secret store and rotate it. The repository contains only test
values in test/E2E configuration.

## 9. Retention and scale

Billing intents/payments have cap-protected reads but no retention policy. The platform
overview loads up to 1000 current subscriptions and 2000 payments; realistic large
deployments need projections/paging.

## 10. Single subscription per organization

The product model owns one subscription per organization (matching the registry). Multiple
products/modules with separate subscriptions, transfers between organizations and
per-branch billing are not implemented and were not in the canonical scope.

## 11. Concurrent work in the same tree

- `M124_WorkflowEngineAndOrgStructure` and the `org`/`workflow` tables in M125 belong to
  concurrent Workflow/OrgStructure work (untracked files in this tree). M125’s `Up` was
  deliberately trimmed to the two SaaS indexes; the Workflow/OrgStructure tables are
  created by M124. They were applied to the test DBs only to keep model ↔ DB consistent.
- `frontend/src/api/client.ts` and `frontend/src/auth/session.tsx` were modified
  concurrently (session-storage handling); the architecture gate failure they cause is
  reported, not hidden or masked by changing the test.
- A stale `DentalLab.Api.exe` (PID 3600, Nov 12 E2E stack) holds port 5299 and locks the
  Debug output DLLs; it cannot be stopped from this session. All builds/tests in the
  hardening pass used **Release**; E2E ran on ports 5399/5390. Nothing was committed for
  Feature 45; unrelated working-tree changes were left untouched.
