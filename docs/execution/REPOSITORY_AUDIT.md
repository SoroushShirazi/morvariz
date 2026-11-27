# Repository Audit — Phases 293–294 (evidence-based, 2026-10-31)

Tracker: Phase 293 (repo + docs audit) / Phase 294 (frontend/backend verification).
HEAD at audit: `f628889`. Method: parallel codebase inspection (backend auth/authz,
docs inventory, frontend routes/auth UX) + targeted code reads + browser probes.
No migrations, no pushes, no prod changes. Working tree holds only the 8
pre-existing screenshot-noise PNGs (untouched, uncommitted).

## 1. Solution graph (verified)

Single `.slnx`: `DentalLab.Api` (Minimal API), `DentalLab.Application`
(`AuthService`, `MembershipService`, `OtpService`, `PortalService`,
`PermissionCatalog`, ports), `DentalLab.Domain` (entities, incl. membership
model `Membership`/`OrgRole`/`MembershipRoleGrant`/`RolePermission`/`Invitation`
/`DentistPortalScope`), `DentalLab.Infrastructure` (EF Core stores, `JwtIssuer`,
`UserAccounts`, senders), tests (Unit 68 / Architecture 8 / Integration 340).
Not in solution: `frontend/` (Vite SPA + `e2e/`) — served optionally via
`Program.cs` static-files + SPA fallback. Installer writes `Jwt:SigningKey`.

## 2. Identity verdict: real and hardened (no parallel system built)

- Passwords: ASP.NET Core Identity PBKDF2 only (ADR-0005), 10+ with
  digit/lower/upper, enforced twice (Identity options + FluentValidation).
- JWT: HS256, 15 min, `sub`=userId, `membership_id`, `org`, `mv` (TokenVersion),
  one `perm` claim per permission, `portal_clinic` informational-only.
  Issuer/audience/lifetime validated, 1 min skew. `ValidateOnStart` + MinLength
  makes the `new string('0',32)` fallback dead code (documented).
- Refresh: opaque 256-bit, SHA-256 hash storage, 14-day expiry, rotation on
  every refresh with reuse detection (revokes whole family + audit). HttpOnly
  `dl.refresh` cookie (`Strict`, `Secure` outside dev), antiforgery on
  cookie-mutating endpoints.
- Sessions: stateless access + server-checked `TokenVersion`; suspend/remove/
  branch-change/role-change bump the version, killing outstanding JWTs.
- Lockout 5/10 min honored on password AND OTP logins; unconfirmed login burns
  no strike. Login/reset/OTP errors generic; audit distinguishes server-side.
- Password-reset (1 h) + email-confirm (2 d): storage-backed, hashed,
  single-use. OTP: salted SHA-256, single-use, resend cooldown, purpose
  allowlist (`login`, `link`), fail-closed 503 without SMS provider.
- OAuth/OIDC: **confirmed absent** (no handlers, config, callbacks; only
  `JwtBearer`). No Google/Apple buttons in UI (0 matches in `src/`). Per repo
  rules: architecture-only + honest unavailable states until credentials exist;
  **no fake provider buttons** (none exist, none added).
- Files: org-match + `assets.*` gates, no public URLs, blind 404s cross-org;
  200 MB cap + allowlist incl. mesh formats. CORS unconfigured (fail-closed).
  Headers: nosniff/sameorigin/referrer/permissions-policy. No CSP (deliberate,
  Vite HMR eval), no Kestrel HSTS (reverse-proxy concern) — both stated in code.
- Secrets: `Jwt:SigningKey` empty default (fails start without override),
  pepper MinLength-validated, `LoggingSender` never logs tokens, installer
  generates the key. Zero TODO/FIXME/HACK in `src/`.
- Frontend sessions: access token memory-only, single-flight refresh,
  `dl:unauthorized/dl:refreshed` events, server-first logout, dirty-logout flag.

## 3. Traceability matrix (docs vs code)

| # | Document claim | Frontend | Backend | DB | Tests | Status |
|---|---|---|---|---|---|---|
| 1 | Ph45 portal slice (perms/gate/catalog) | wizard E2E-pinned | ceiling `portal.read+portal.orders.create`, server-derived clinic, idempotent submit, dup warnings | scope tables | `DentistPortalScopeTests` exact-ceiling + 403 | VERIFIED |
| 2 | BUG-001 unknown-org wall | `layout.tsx:249-267` wall + gate link | server still authoritative | — | `app-shell` wall test | VERIFIED |
| 3 | BUG-002 outbox race → settled assertions | `dashboard.spec:186-213` poll-then-assert | — | — | green every leg since | VERIFIED |
| 4 | Case-flow endpoint + panels | `Home CaseFlowPanel`, 9-KPI row | `CaseService.CaseFlowAsync` (1..90, exact buckets) | none (history read) | `CaseFlowTests` + forbidden | VERIFIED (doc fixed: **no 10k row cap exists** — cap would corrupt counts; claim removed) |
| 5 | Task saved views (M38) | queue views UI | endpoints + service + store | `M38_TaskSavedViews` applied | `TaskSavedViewTests` | VERIFIED; case views correctly absent (blocked P2-1) |
| 6 | Notification inbox | none (correct) | only `notifications.*` perm strings | none (correct) | none (correct) | VERIFIED absent = Phase 66 BLOCKED holds |
| 7 | Auth UX premium | `AuthFrame` split panel, states, autofill, guards (accept page fixed this batch) | hardened (see §2) | Identity tables | login/workspace/governance suites | VERIFIED with fixes below |
| 8 | Permission groups | Roles page: CRUD + domain-grouped perm editor; members effective-perms | catalog + grant guards + ceiling | role tables | governance suites | VERIFIED core; descriptions/counts/preview = Phase 295 next |

## 4. Defects found and fixed this batch

1. **P3 doc**: roadmap "10k-row cap" false — removed; rationale recorded (exactness over truncation).
2. **P2 i18n**: `effectivePermissions` mojibake (`???`) in fa + ar — replaced with
   `دسترسی‌های مؤثر (اجتماع نقش‌ها)` / `الأذونات الفعالة (اتحاد الأدوار)`
   (renders on Members page §871; covered by governance `members see which
   roles grant each permission` test).
3. **P2 auth UX**: AcceptInvite lacked password visibility toggle + double-submit
   guard and used plain `Page` while every other public auth page uses
   `AuthFrame` — now `AuthFrame` + shared `PasswordField` + `if (busy) return`.
   Verified by temp probe (render/toggle/honest-422 on junk token, en+fa shots
   `ux-after/70-accept-{en,fa}-1280.png`), probe deleted after run.
4. **P3**: `Org.tsx` submit lacked `if (busy) return` (only `disabled`) — added.
5. **Docs hygiene**: roadmap title 62–71 → 62–70 (no Phase 71 exists); removed
   verbatim-duplicated Phase 70 block + stray screenshot line; 63/64/65/67
   "commit pending" → real hashes (`b3461e3/197682b/2f4422e/2a2172d`).
6. **Stale docs flagged (not rewritten)**: `README.md` (claims M03 state),
   `docs/release/KNOWN_GAPS_AND_DECISIONS.md` (contradicted by Phase 45/M38/
   portal slice — marked stale in-repo already). History preserved; no mass edit.

## 5. Conflicts resolved / deferred

- Roadmap `PHASE_STATUS.md` "no VERIFIED without committed evidence" vs old
  "commit pending" labels → resolved by recording real hashes.
- "10k-row cap" vs unbounded-but-exact code → code wins (correctness); doc fixed.
- Duplicate Phase 70 block → removed; no information lost.
- Google/Apple/SSO/passkeys: no code, no creds → architecture-only per approval
  boundaries; login UX work proceeds without fake buttons.

## 6. Blockers carried forward (unchanged, approval-gated)

Notification entity+migration; case saved views table; recipes/BOM; rule store;
integration/webhook ledger; AI provider; dentist-approval semantics; month-grid
scheduling. No migration proposed or applied in this batch.

## 7. Verification evidence (this batch)

- `tsc --noEmit` clean. Accept probe 1/1 (en+fa render/toggle/honest error,
  zero pageerrors). Governance+workspace focused 6/6 desktop (roles rename +
  grant, member roles/branches, effective-perms render, ownership transfer,
  invite honesty, shortcuts). Full `governance.spec` 4/4 desktop with all batch
  changes applied. No failures, no retries, no skips.
