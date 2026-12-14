# Feature 40 — FINAL-REPORT.md (Branded Customer Experience)

## A. Executive Summary

- **Exact identity:** Feature 40 — Branded Customer Experience,
  Group 5 — Customer Portal & Clinic Experience (previous: Feature 39 —
  Clinic Collaboration Workspace; next: Feature 41 — Customer Success
  Intelligence, not started).
- **What was implemented:** organization-level branding over existing
  rails — draft/publish lifecycle with atomic snapshots, validated logo
  workflow on the existing DigitalAsset pipeline, hex colors with contrast
  guidance, custom-domain validation + DNS-verification lifecycle (honest
  pending/failed states; activation gated on missing infrastructure),
  org-aware invitation emails + preview, branded clinic portal shell via a
  single provider, `branding.read`/`branding.manage` permissions with
  server-side enforcement and cross-org isolation tests.
- **Overall verified status:** Complete with two honest external blockers
  (domain *activation* needs TLS/proxy automation; custom sender domains
  need an email provider + DNS-auth flow). Nothing mocked as complete.
- **Important limitations:** verified→active is refused (no provisioning);
  sender identity stays platform-controlled; SVG logos rejected (no
  sanitizer); single-instance SSE unchanged; org cannot force dark theme.

## B. Repository Baseline

- Branch `master`, HEAD `f856007` (+ uncommitted Features 36–39 work,
  verified green and preserved).
- Solution `DentalLab.slnx`; .NET 10 / EF Core / SQL Server; React 19 +
  Vite; xunit + Playwright. Test DBs `DentalLabOs_Test_Mp26` (integration),
  `DentalLabOs_Test_E2E` (browser).
- Predecessors verified present before implementation: portal shell +
  clinic scope (F36), tracking projection + SSE (F37), prescription wizard
  + history (F38), collaboration workspace (F39). No predecessors modified
  except the additive invitation-display-name branding hook.

## C. Implementation Summary

- **Domain:** `OrganizationBranding` (draft, 1:1 Org), `...Publication`
  (immutable snapshots), `OrganizationDomain` (lifecycle + challenge),
  `BrandingRules` (hex/contrast/punycode helpers, unit-tested).
- **Backend:** `BrandingService` (draft/validate/publish/resolve/logo/
  email-preview), `OrganizationDomainService` (normalize/claim/verify/
  disable/remove/activate-gate), `BrandingHostResolver` (Active-only
  mapping), `IDnsTxtResolver` (DnsClient default), `BrandedEmailComposer`.
- **Database:** M117 (schema `branding`, 3 tables, unique OrgId + unique
  HostLower + status indexes), RowVersion concurrency.
- **API:** `BrandingEndpoints` (24 routes) + validators; portal published
  branding + published logo bytes; email preview (synthetic, never sends).
- **Frontend:** `BrandingContext` provider (scoped CSS vars, text fallback,
  clears on context change), portal shell logo+name+color, `BrandingPage`
  settings (identity/logo/colors/preview/email/domains/history), nav entry
  under Organization (perm-gated), 83-key fa/en/ar/de strings.
- **Assets:** logo variants as DigitalAsset refs (PNG/JPEG ≤2MB, ≥64px,
  signature-sniffed pipeline, never external URLs).
- **Email:** published display name in invitations; branded preview of
  invite/reset/confirm; sender stays platform-controlled.
- **Domain:** validation → challenge → real DNS TXT verify → honest
  Failed; activation refused without provisioning.
- **Security:** per-request org/permission/asset checks; blind 403/404s;
  no anonymous branding endpoint; no custom CSS/JS/HTML; text-only email.
- **Localization:** fa/en/ar/de via Dict; RTL verified; dates localized.

## D. Eleven-Component Acceptance Matrix

| # | Canonical component | Backend | Frontend | Integration | Security | Tests | Evidence | Status | Remaining work |
|---:|---|---|---|---|---|---|---|---|---|
| 1 | Organization Branding | draft/publish service, lifecycle, atomic snapshots | settings overview + provider + portal shell | 10 INT | ownership + version gates | 31 unit + 10 INT + 4 E2E | screenshots | Complete | none |
| 2 | Logo | asset pipeline reuse, variants, upload/assign/remove | logo section + preview + portal header | 10 INT | org revalidation, raster-only | 10 INT + 4 E2E | screenshots | Complete | SVG unsupported by design |
| 3 | Colors | hex validation, contrast warnings + suggestions | color editor + portal preview | 10 INT | token-only mapping, no arbitrary CSS | 31 unit + 10 INT + 4 E2E | screenshots | Complete | none |
| 4 | Branding Configuration | typed draft/published/versioned model, server validation | editor + validate + publish | 10 INT | concurrency 409, no draft leak | 10 INT + 4 E2E | screenshots | Complete | none |
| 5 | Custom Domain | validation, ownership, challenge lifecycle, honest activation gate | domains UI | 10 INT | uniqueness, spoofing, enumeration tests | 10 INT + 4 E2E | screenshots + logs | Partially Complete | activation infra-blocked |
| 6 | Email Branding | composer + invite integration + preview | email preview (draft/published, fa/en) | 10 INT | no sender claims, synthetic only | 10 INT + 4 E2E | screenshots | Partially Complete | provider/sender blocked |
| 7 | Portal Branding | published resolver + fallback | provider, shell, tracking/rx/collab pages | 10 INT + portal tests | per-request org scope | 10 INT + 4 E2E | screenshots | Complete | none |
| 8 | Isolation Between Organizations | org checks everywhere, blind 403/404 | UI gating + forbidden state | 10 INT | 24-scenario coverage | 10 INT + 4 E2E | SECURITY-REVIEW.md | Complete | none |
| 9 | Theme Persistence | backend-authoritative, versioned snapshots | provider + refresh/switch/logout clearing | 10 INT | no cross-tenant cache | 10 INT + 4 E2E | reload assertions | Complete | multi-tab needs reload |
| 10 | Branding Permissions | branding.read/manage catalog + enforcement | nav gating + forbidden state | 10 INT | direct-API 401/403 tests | 10 INT + 4 E2E | PERMISSIONS.md | Complete | none |
| 11 | Safe Customization Boundaries | closed token contract, injection rejection | no custom CSS/HTML/JS surfaces | 10 INT | threat matrix verified | 31 unit + 10 INT + 4 E2E | SECURITY-REVIEW.md | Complete | CSP remains platform-level |

## E. Detailed Component Evidence

1. **Organization Branding** — draft auto-init defaults displayName to
   LegalName; update bumps DraftVersion (409 on stale); publish snapshots
   v+1 atomically; portal shows published or fallback (`isFallback`).
2. **Logo** — PNG 128px uploads and publishes; SVG rejected by content type;
   >2MB rejected; 1px image rejected by 64px rule; bytes never deleted on
   ref removal; portal serves published bytes only (draft 404s).
3. **Colors** — `#rrggbb` only; `#808080` yields warning + `#000000`
   suggestion yet `canPublish: true`; invalid hex 422s.
4. **Configuration** — validation endpoint itemizes errors/warnings;
   concurrent publish with stale version 409s.
5. **Custom Domain** — `https://evil…/path`, IPs, localhost, reserved TLDs
   rejected; duplicate claim 409 (same message cross-org); real DNS TXT
   check fails honestly for uncontrollable domains (24s bounded lookup,
   attempt recorded, status Failed); activation 409 with infra message.
6. **Email** — invite carries published display name (verified via
   TestMailBox); preview renders draft/published/fallback for
   invite/reset/confirm × fa/en with masked tokens; reset/confirm stay
   platform-generic (no org context at send time).
7. **Portal** — shell header shows published logo + display name + brand
   color; tracking/prescription/collaboration pages render under the same
   branded shell (screenshots); fallback restores platform identity.
8. **Isolation** — cross-org GET/PUT/publish/logo-assign 403/404; other-org
   asset link 404; org-B session sees no org-A content; spoofed Host header
   returns own branding; org switch re-resolves.
9. **Persistence** — reload/new-tab assertions (REST refetch); publish
   survives refresh; logout clears provider; draft edits never reach portal
   before publish (draft-isolation E2E).
10. **Permissions** — read-only role: GET 200, PUT/publish 403; no-perm
    role: GET 403 + forbidden UI; portal ceiling untouched.
11. **Boundaries** — closed variant allowlist; hex-only colors; no URL
    fields; SVG rejected; no `style` injection (CSS vars only); CSP
    unchanged (no new vectors).

## F. Architecture and Data Model

- Entities/relationships/services/APIs/migrations: see ARCHITECTURE.md
  and DATA-MODEL.md (3 tables, `branding` schema, unique OrgId/HostLower,
  RowVersion, no cross-schema FKs).
- Caching: none shared (API no-store; provider is per-component memory
  cleared on context change). Domain resolution: Active-only + canonical
  fallback.

## G. Security and Isolation

See SECURITY-REVIEW.md (23 threat scenarios with mitigations and test
pointers). Org mismatch → 403; unknown/foreign ids → blind 404; portal
endpoints re-check asset visibility per request; challenge values only on
Pending/Failed staff views; audit on every mutation.

## H. Test Results

- Backend build: 0 errors. Frontend: `tsc` clean, `check-i18n` 0 problems,
  `vite build` ok.
- Unit (new): 31/31 `BrandingRulesTests`. Unit (full): **499/499**.
- Architecture: **10/10**.
- Integration (new): **10/10** `BrandingTests` (Mp26).
- Full integration suite: **767/767 passed**, EXIT=0, 5 m 27 s
  (`$env:TEMP\f40-reverify-full.log`). 742 prior + 15 Feature 39 portal +
  10 Feature 40 branding; no regressions.
- Browser E2E: 4/4 desktop-1280 (`mp40-evidence.spec.ts`); mobile-390:
  skipped by viewport gate (mobile/tablet covered inside desktop runs).
- No unrelated suites broken at report time; pre-existing warnings only.

## I. Browser and E2E Evidence

- E2E-01 first setup/publish/portal: passed (EN desktop).
- E2E-03/04 invalid logo + color accessibility: passed.
- E2E-05 draft isolation: passed (portal shows fallback until publish).
- E2E-06 A/B isolation + switch: passed (EN+FA).
- E2E-07 unauthorized: passed (403 UI + API).
- E2E-08/10/20 domain validation/failure/removal: passed (real DNS,
  honest Failed).
- E2E-09 real verification success: environment-blocked (no controllable DNS).
- E2E-11 host-header: passed at API level (integration); browser Host
  spoofing not possible via Playwright (no Host override) — documented.
- E2E-12/13 email preview EN+FA + fallback: passed; nothing sent.
- E2E-14 portal integration (tracking/rx/collab): passed with screenshots.
- E2E-15 refresh/persistence: passed (reload assertions).
- E2E-16/17 mobile/tablet/RTL: passed with overflow assertions.
- E2E-18 switch race: covered by isolation test (separate contexts, no shared state).
- E2E-19 concurrent publication: passed via API (409, no overwrite).
- Viewports: 1280 desktop, 768 tablet, 390 mobile; FA RTL + EN LTR asserted.

## J. Screenshots

See SCREENSHOTS.md (15 genuine captures, synthetic data only).

## K. Changed Files

Added:
- `src/DentalLab.Domain/Branding/OrganizationBranding.cs`
- `src/DentalLab.Application/Branding/{BrandingService,OrganizationDomainService,BrandedEmailComposer,ImageDimensions,Ports/OrganizationBrandingStores}.cs`
- `src/DentalLab.Infrastructure/Branding/{OrganizationBrandingStore,DnsClientTxtResolver}.cs`
- `src/DentalLab.Infrastructure/Persistence/Configurations/BrandingConfigurations.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261110133721_M117_OrganizationBranding*.cs`
- `src/DentalLab.Api/Endpoints/BrandingEndpoints.cs`
- `frontend/src/branding/BrandingContext.tsx`
- `frontend/src/pages/Branding.tsx`
- `frontend/src/i18n/portalBrandingStrings.ts`
- `frontend/e2e/mp40-evidence.spec.ts`
- `tests/DentalLab.IntegrationTests/BrandingTests.cs`
- `tests/DentalLab.UnitTests/BrandingRulesTests.cs`
- `docs/features/feature-40-branded-customer-experience/` (12 docs + 15 screenshots)
Modified:
- `Directory.Packages.props`, `DentalLab.Infrastructure.csproj` (DnsClient)
- `OperationsDbContext.cs`, `DependencyInjection.cs`, `PermissionCatalog.cs`
- `MembershipService.cs` (branded invite display name)
- `TestInfrastructure.cs` (reset schema + invite org capture)
- `Program.cs` (routes + validators), `Portal.tsx` (branded shell),
  `App.tsx` (route), `layout.tsx` + `navMeta.ts` (nav entry),
  `strings.ts` (i18n registration)

## L. Database and Migration Safety

- M117 additive only (new schema + 3 tables + 4 indexes); applied to
  `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_E2E`; existing data
  preserved; no destructive operations; rollback = drop new tables.
- Test isolation: `branding` schema added to Respawn reset list.

## M. Limitations and Blockers

- **External:** domain activation (no TLS/proxy automation); custom email
  sender domains (no provider/DNS-auth); successful real-DNS verification
  demo (no controllable DNS zone).
- **Environment:** none (all suites runnable locally).
- **Remaining gaps:** none P0/P1; P2: history-style publication list has no
  restore action (restore = new publication; documented); P3: brand color
  does not theme lab internals (portal-only by design).

## N. Final Repository State

- Branch `master`, HEAD `f856007`; all Feature 40 work uncommitted.
- E2E stack stopped after verification (ports free); no production data
  touched; no destructive DB operations.
- Full-suite log: `$env:TEMP\f40-reverify-full.log`.

## O. Next Roadmap Item

**Feature 41 — Customer Success Intelligence**

Feature 41 is not started in this task.
