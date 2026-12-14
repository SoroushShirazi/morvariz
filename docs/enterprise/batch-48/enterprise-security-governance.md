# Enterprise Security Governance

Classification: VERIFIED | DECISION REQUIRED | EXTERNAL

## Implemented (VERIFIED)

Role separation (owner bypass is per-org; ceiling for portal; non-owners can't escalate), admin-action audit (every membership/role/org/branch/invite action audited + exportable), membership history (`UX_Membership_Active_User_Org` preserves suspended/removed rows), no delegated cross-org admin, sensitive-data minimization (Batch 47 redaction; portal field-redacted DTOs; dentist-by-email resolution), revocation (`TokenVersion` + status → 401; refresh-reuse family revoke; password reset revokes all), session management (15m access, rotating refresh, HttpOnly/Strict/Path-scoped cookie contract tests), background identity (explicit `TenantId` pass-through, no ambient privilege).

## Not implemented / not claimed

SSO/SCIM: no requirement evidenced; no contracts; do not implement. Data residency: single SQL Server `localhost` deployment; no per-org residency controls. Compliance: NO claim of ISO/SOC 2/HIPAA/GDPR from code inspection — technical capabilities above are necessary but not sufficient; legal/contractual review is EXTERNAL. Authenticator/OTP details (`M35/M36`) unchanged by this batch.

## Decisions required

Cross-org support access model (if ever needed: tenant-scoped, time-boxed, fully audited — currently NONE), residency policy, SSO/SCIM requirement, backup/restore RPO/RTO owner (phase 509 `NOT_STARTED`, reported `unverified`).
