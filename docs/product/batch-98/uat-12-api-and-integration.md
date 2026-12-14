# UAT-12 API & Integration (actor: partner app, sandbox only)

Steps: partner identity → scope grant → auth → allowed API → denied API → outbound webhook (simulated) → duplicate delivery (idempotent) → retry → revocation → cross-tenant denial.
Expected: hash-only keys (shown once), SSRF-guarded callbacks, no live dispatch.
Actual: EXECUTED (PartnerPlatformTests 8/8 + partner/saas live specs). PROHIBITED: production credentials, live endpoints.
