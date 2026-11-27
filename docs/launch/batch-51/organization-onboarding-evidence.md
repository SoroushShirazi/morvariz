# Organization Onboarding Evidence

Classification: INTERNAL SIMULATION (all below) | DECISION REQUIRED (real onboarding)

No real organization was created, no real identity touched, no invitation sent in Batch 51. The flow below is proven by automated suites on isolated Test DB — INTERNAL SIMULATION, not pilot evidence.

## Verified flow (suites green, Batch 50: 358/358; re-confirmed Batch 51 selection 46/46)

1. Organization creation/provisioning: memberless `POST /api/v1/orgs/` → `Status=Active`, owner membership, 3 seeded roles, audit row (M04 suites).
2. Initial administrator: creator is per-org owner (`IsOwner` bypass scoped to own tenant only).
3. Membership: invite (hash token, TTL, roster/ceiling checks) → accept → active; suspend/remove with reason + protections; reactivation `Suspended→Active` only (M04 + Batch 48 removal/bump tests).
4. Roles: `roles.manage` + non-escalation + portal ceiling; ownership transfer owner-only + same-org + RowVersion race (suites).
5. Configuration: time zone, branches (create/deactivate, no delete), no closure path (DECISION REQUIRED).
6. Clinic association: clinic + dentist roster + price overrides; portal scope per clinic with blind 404 (portal suites).
7. Portal access: dentist login → own-clinic cases/orders/files only; staff excluded from portal (suites assert 403/404 matrix + no storage-key/uploader leakage).
8. Notifications: UNSUPPORTED — onboarding must not configure or promise them.
9. Readiness checks: `/health/ready` + login → org read → case read → queue depths smoke (documented procedure; executed against Test, not a pilot host).

## Isolation gate before any real activity

Cross-org blind 404, no privilege carryover, `TokenVersion` revocation, suspended-write-block — all suite-proven. Re-verify against the provisioned pilot host before admitting any real-adjacent data (even demo data): repeat the smoke + one cross-org negative probe.
