# Security & Permission Review — practical, no certification claims

## Verified controls (2026-11-15)

JWT bearer + HttpOnly refresh + rotation + reuse-revoke; antiforgery on cookie
mutations; rate limits; lockout 5/10min; anti-enumeration; per-request scope
re-check (incl. portal); memberless gate (AllowMemberless only); audit log with
correlation IDs; no CORS (same-origin correct for installed single-host).

## In scope for this pass (backend e2e + direct API probes)

- Cross-org / cross-membership / expired-token / unauthenticated matrix per group.
- IDOR probes: foreign orgId/caseId/assetId/file URLs → blind 401/403/404.
- Upload validation (type/size/name), download authorization, no public URLs.
- AI isolation: copilot answers cite only in-scope records (spot-verified live).
- No secrets in logs/responses (sweep on every run's artifacts).

## Explicitly NOT claimed

No penetration test, no compliance certification, no fuzzing harness. Social
login and real email/SMS remain unconfigured by design (documented, not silent).
