# ADR-0005 — ASP.NET Core Identity with Replaceable Auth Boundary

- **Status:** Accepted · **Date:** 2026-10-19 · **Grounding:** owner decision C-2 (M00); OIDC deferred but must stay possible.
- **Context/Problem:** M04 needs users, memberships, invitations, and token auth now; SaaS SSO (OIDC) may come
  later. Identity choice must not weld the domain to one provider.

## Options
1. ASP.NET Core Identity (users/roles/passwords/tokens in our SQL DB) behind an auth abstraction (accepted direction).
2. External OIDC provider from day one. 3. Hand-rolled password/token system.

## Pros/Cons
- Opt1: + self-contained, + works offline on current host, + full membership model control; − we own password
  hashing/lockout/email-confirm flows (well-trodden), − SSO later needs integration work.
- Opt2: + delegated security/SSO; − new external dependency + ops + cost before any customer needs it.
- Opt3: − unjustifiable crypto/maintenance risk; rejected.

## Decision
Option 1. Identity owns credential storage/verification ONLY; all authorization (memberships, permission
claims, resource checks) lives in Application behind `ICurrentPrincipal`/`IMembershipResolver` ports, so an
OIDC provider can later satisfy the same ports. Dentist portal, service accounts, and AI principals are
memberships with scopes (M01 roles matrix), not special cases.

## Rationale
Owner-approved; fastest safe path to M04; boundary design keeps the OIDC door open without paying for it now.

## Consequences
+ M04 unblocked on current infra. − Password-reset/email flows need a mail adapter (decision deferred to M04; no provider wired);
− future OIDC = new ADR + migration of credential links (Membership rows persist; credential type changes).

## Impact on contexts & M01
C1/C2 model stands (User global, Membership tenant-scoped). No M01 change.

## Risks & mitigations
Weak password/token practice → Identity defaults hardened (lockout, hasher v3, short-lived tokens, refresh
rotation) + security tests (M23). Provider lock-in → ports reviewed in M03 arch tests (Application never
references Identity EF stores).

## Validation
M04: login/lockout/refresh/invite/last-owner/suspension tests; arch test: Application→Identity.EF forbidden.

## M04 amendment (2026-10-19, implemented & tested — 75/75 green)
- Token format: JWT access (15m, `sub`/`membership_id`/`org`/`branch?`/`perm[]`/`mv`) + opaque rotating
  refresh (14d, hashed, single-use, reuse-revokes-family). No cookies (API-first; cookie transport deferred).
- Memberless tokens (fresh signups, zero perms/org) accepted ONLY on `[AllowMemberless]` endpoints
  (first-org creation). Full login shape is stable: `{requiresSelection, tokens, memberships}`.
- Storage-backed security tokens (hashed, expiring, single-use) replace DataProtection token providers:
  auditable, consumable, no key-ring dependency. Single-attempt burn semantics (documented in tests).
- Senders behind `IUserTokenSender`: dev inbox (gitignored files) vs production logging sender
  (metadata only, delivery=manual). Mail/SMS provider still unwired — explicitly deferred (M17), not claimed.
- Login requires confirmed email; lockout 5×/10m; password policy 10+upper+lower+digit (mirrored in FV).
- MFA: NOT implemented (no M04 requirement; recorded for a future slice).
