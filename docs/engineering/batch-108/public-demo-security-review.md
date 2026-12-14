# Public Demo Security Review (Batch108)

## Guest boundary
- Auth mandatory (401 anon on all org APIs — verified live). Least-privilege demo.tech (9 catalog permissions, no finance/admin/override). No anonymous demo mode exists.
- Tenant boundary server-side (`ctx.OrgId` + blind 404/403): owner token vs foreign org → 403 (verified live). Cross-tenant reads impossible even with a valid token for another org (covered by `EnterpriseTenantIsolationTests` + `ClinicIsolationTests` + `DentistPortalScopeTests` in the backend suite).
- `platform.admin` grants nothing (verified in authorization code). No secret/env/config endpoints in the API surface used by the demo.

## Abuse controls (unchanged, active in Demo)
Auth rate limiting 120/min with 429 + Retry-After; request validation (422, no stack traces to guests — problem+json); file upload size limits + type checks (STL 1.9MB accepted, validated); HttpOnly refresh cookies; CSRF/antiforgery per existing setup; session revocation via logout/refresh rotation.

## Tunnel posture
Only `:5390` (web) would be tunneled — never SQL Server (1433), never raw API, never Swagger/dev. Tunnel is explicit, short-lived, killable; credentials rotated after each share (reset + re-seed). No guest email allow-list is configured (documented gap — owner shares credentials 1:1 instead).

## Residual risks (accepted, documented)
- Vite dev server (not hardened prod host) faces the guest — acceptable for a time-boxed demo with a trusted guest, NOT for open public exposure (stated in owner guide).
- No WAF/bot protection; rate limits are the only throttle.
