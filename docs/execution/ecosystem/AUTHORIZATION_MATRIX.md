# Authorization Matrix — Mechanism (verified) + Resource Rules

## Verified mechanism (2026-11-15, code-read + live memberless test)

- JWT bearer (15 min) + HttpOnly refresh cookie + rotation + reuse-revoke; antiforgery on cookie endpoints; rate limits on auth endpoints; lockout 5/10min; anti-enumeration responses.
- Per-request `MembershipScopeMiddleware` AFTER auth, BEFORE authorization: membership+org status, token-version match, portal-scope re-check from store (never trusted from token alone).
- `RequireSession`/`RequireMember` + `[AllowMemberless]` (first-org only) + `RequireAuthorization("perm:...")` via `PermissionPolicyProvider`; custom result handler returns problem+json (no challenge header).
- **Proven live:** memberless token passes ONLY `[AllowMemberless]` endpoints; everything else 401s without oracle details.
- CORS: NO policy configured (same-origin only — correct for the installed single-host app; any cross-origin use needs an explicit allow-list, never `AllowAny*`).
- Social login: absent (no handlers/keys) — stays unadvertised.

## Resource matrix (mechanism = VERIFIED; per-row enforcement = TO-VERIFY unless noted)

| Resource | Owner | Readers | Writers | Notes/Status |
|---|---|---|---|---|
| User account/profile | self | self, org admins (limited fields) | self | TO-VERIFY field scoping |
| Org, branches, roles | org (owner/admins) | members per `perm:*` | owner/admins | VERIFIED pattern (existing e2e) |
| Cases | creating org | org members w/ case perms; clinic via portal scope (scoped fields) | assignees w/ task perms | VERIFIED |
| Patient profile (NEW) | patient | patient; linked clinic staff per relationship+consent | patient (self fields); staff (clinical fields only) | NOT_IMPLEMENTED |
| Clinical records (NEW) | authoring org | patient ONLY if visibility=patient-visible AND link active | dentist w/ clinical perm | NOT_IMPLEMENTED |
| Documents | uploader org | grantees with unexpired shares | uploader org | PARTIAL (infra exists; patient grants missing) |
| Messages (NEW) | participating org | thread participants by role scope | participants | NOT_IMPLEMENTED |
| Appointments (NEW) | clinic | involved parties | clinic staff; patient requests only | NOT_IMPLEMENTED |
| Consent records (NEW) | patient (+ org copy) | patient; authorized staff | patient (sign/withdraw); staff (publish) | NOT_IMPLEMENTED |
| Finance (patient view) | clinic | invoice patient only | clinic finance roles | PARTIAL (backend exists; patient scope missing) |
| Lab internals (costs, staff, other cases) | lab | lab staff only | lab staff | VERIFIED by existing tests — MUST stay invisible to patients |
| AI retrieval | — | scoped to caller (user+org+relationship) | — | VERIFIED for copilot grounding; patient scoping TO-BUILD |

Rules: frontend hiding is NEVER a boundary; every row above needs a backend test attempting cross-principal access (403/404 without oracle differences); AI/background jobs/files/notifications obey the same matrix.
