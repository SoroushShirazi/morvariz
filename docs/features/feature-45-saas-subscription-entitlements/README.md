# Feature 45 — SaaS Subscription & Entitlements

**Group 6 — Commercial / Enterprise · Feature 45**

This folder records the canonical scope, the implemented subscription/entitlement
system, its security model, test results and genuine browser evidence.

## Authoritative sources

| Source | Location |
|---|---|
| 50-feature audit | `docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md` §Feature 45 (line 1599) |
| Official backlog | `docs/audits/DENTALLAB-OS-50-FEATURE-BACKLOG.md` §P1-08 (Feature IDs 44, 45) |

The repository has no numbered component list. The canonical scope is the audit §H
remaining work: **billing provider adapter/contracts; prices/trials/grace/proration/
dunning; quota enforcement across features; platform-admin plane; plan-change approvals;
revenue reporting**. Feature 44 reporting work is separate and complete.

## What is implemented

1. **Billing adapter/contracts** — `IBillingProvider`, deterministic
   `SandboxBillingProvider` (HMAC-SHA256, constant-time verification), checkout intents
   with commercial snapshots, provider webhook inbox and verified event processing in a
   single transaction (rollback on failure, `ExternalRef` convergence). Activation happens
   only after a signature-verified event; the browser never determines payment state.
2. **Commercial terms** — platform-published price book (amount, currency, Monthly/Yearly,
   trial, grace, member/branch/storage limits, effective dates; previous window
   auto-closed). Subscription revisions snapshot the terms; plan/price edits never rewrite
   history.
3. **Lifecycle** — Draft → PendingActivation → Trialing → Active → PastDue → Suspended →
   CancellationPending/Cancelled/Expired, validated transitions, trial/period/grace
   monitor (fail-closed timestamps; plan changes applied before renewals), dunning cap,
   end-of-period cancellation and resume. Subscription cancellation
   never deletes organization data. `Draft` is denied access, never a free tier.
4. **Entitlements** — one evaluator (status gate → override → plan → legacy grandfather)
   with explicit reason codes (`trial`, `grace`, `not-in-plan`, `trial-expired`,
   `grace-expired`, `subscription-inactive`, …) and no cache to go stale.
5. **Quotas** — seat (active members + pending **unexpired** invitations;
   invite/accept/reactivate guarded) and branch limits enforced
   server-side inside a serializable transaction plus a fail-closed SQL Server
   application lock (numeric limit governs, else `enterprise.branches` feature);
   concurrent creation cannot exceed a hard limit. Storage limit is
   measured and shown; see limitations.
6. **Platform plane** — configured operators only (`Saas:Platform:AdminUserIds/AdminEmails`,
   plus a documented test-only domain). Tenant overview/detail, per-tenant
   suspend/reactivate/subscription/override actions (no target membership required),
   price publishing, plan-change decisions, billing-event inbox, revenue.
7. **Plan approvals** — organizations request; operators approve/reject in a serializable
   transaction. Immediate upgrades settle proration deterministically (sandbox auto-settle
   only); period-end changes apply at period end for `Active` tenants. Direct
   plan changes require the platform plane and re-snapshot price terms.
8. **Revenue** — contracted monthly value from price snapshots and collected amounts from
   succeeded payments, per currency, explicitly **not** recognized revenue.

## Documents

| Document | Contents |
|---|---|
| [DISCOVERY.md](DISCOVERY.md) | Sources, existing implementation, verified gaps, scope decisions |
| [TRACEABILITY.md](TRACEABILITY.md) | Requirement → implementation → evidence |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Domain, lifecycle, entitlement/quota/billing flows, boundaries |
| [ENTITLEMENTS-AND-QUOTAS.md](ENTITLEMENTS-AND-QUOTAS.md) | Evaluation, precedence, limits, concurrency |
| [BILLING-AND-PAYMENTS.md](BILLING-AND-PAYMENTS.md) | Provider boundary, webhook security, trials/grace/dunning/proration, revenue |
| [API-CONTRACTS.md](API-CONTRACTS.md) | Every endpoint |
| [DATABASE-AND-MIGRATIONS.md](DATABASE-AND-MIGRATIONS.md) | M122–M125, constraints, retention, recovery |
| [SECURITY-AND-ISOLATION.md](SECURITY-AND-ISOLATION.md) | Operator boundary, tenant isolation, webhook/payment safety, negative tests |
| [UI-UX-VERIFICATION.md](UI-UX-VERIFICATION.md) | Tabs, states, screenshots, RTL/responsive/a11y |
| [TESTING-AND-VERIFICATION.md](TESTING-AND-VERIFICATION.md) | Exact commands, results, performance |
| [KNOWN-LIMITATIONS.md](KNOWN-LIMITATIONS.md) | Honest external and scope limits |
| [FINAL-REPORT.md](FINAL-REPORT.md) | Acceptance matrix and evidence |
| `evidence/` | 9 genuine screenshots (EN/FA, 390/768/1280/1440) |

## Operational setup

```jsonc
{
  "Saas": {
    "Platform": { "AdminUserIds": ["..."], "AdminEmails": ["ops@example.com"] },
    "Billing": {
      "Provider": "sandbox",
      "WebhookSecret": "<32+ chars, from secret store>",
      "AllowSandboxCompletion": false,   // true only in test/demo
      "MaxDunningAttempts": 3,
      "AutoSettleRenewals": false,       // test-only convenience
      "MonitorEnabled": true,
      "MonitorIntervalSeconds": 300
    }
  }
}
```

- Prices are published by a platform operator before checkout can start; without a price,
  the API returns an honest conflict (“no price is configured”).
- The provider must be configured with a webhook secret; otherwise checkout returns a
  dependency error. Only the sandbox adapter ships in this repository.
- Tests set the sandbox secret, sandbox completion and `lab.test` operator domain in
  `TestInfrastructure`; the E2E stack script sets equivalent development-only values.
