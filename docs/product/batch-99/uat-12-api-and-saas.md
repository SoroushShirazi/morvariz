# UAT-12 Partner API & SaaS (Batch99 closure)

Purpose: scoped external access + tenant lifecycle without bypass. Actor: partner app (API key) / org admin (SaaS UI). Entry: partners/subscription pages + `/partner/v1`. API: register → approve → issue (shown once) → scoped reads → webhook sub → delivery → replay → revoke; tenant provision → subscription revisions → entitlements → usage → suspend/reactivate → export.
Expected: scope+entitlement+permission all enforced; hash-only keys; simulated dispatch; no cross-tenant reads; plan≠permission. Actual: EXECUTED live (saas 2/2, batch97 E2E-10, PartnerPlatformTests 8/8). Sandbox only.
