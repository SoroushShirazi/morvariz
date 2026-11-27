# Feature 40 — DISCOVERY.md (Branded Customer Experience)

Verified against the actual repository (branch `master`, HEAD `f856007`;
Features 36–39 as implemented in this working tree, uncommitted).
Read-only inspection; no source modified during discovery. The Feature 39
report was used as a pointer only — every claim below was re-verified.

## 1. Repository baseline

- Single solution `DentalLab.slnx`; backend `src/DentalLab.{Domain,
  Application,Infrastructure,Api}`, frontend `frontend/` (React 19 + Vite,
  react-router), tests `DentalLab.{IntegrationTests,UnitTests,
  ArchitectureTests}`.
- Branch `master`, HEAD `f856007`. Working tree has uncommitted work from
  Features 36–39 (portal, tracking, prescription, collaboration) — all
  present and green.
- DB provider SQL Server (EF Core). Migration head on disk:
  `M116_CollaborationAnnotations`; test DBs `DentalLabOs_Test_Mp26`
  (integration) and `DentalLabOs_Test_E2E` (browser).
- `dotnet ef` uses `OperationsDbContextDesignFactory`, which reads
  `DENTALLAB_DESIGN_CONNECTION` (defaults to `DentalLabOs_Design`) —
  migrations must target test DBs explicitly (lesson from Feature 39).

## 2. Organization model

- `Organization` (`Domain/Organization/Organization.cs`): OrgId (== tenant),
  LegalName, Status (Active/Suspended/Archived), TimeZone, OwnerMembershipId,
  RowVersion. **No branding fields of any kind** (verified: no Logo/Brand/
  Theme/Color/Domain members anywhere in Domain or Application).
- `Branch`: sub-scope, never an isolation boundary. Branding is org-wide by
  existing model (no branch branding; not invented).

## 3. Portal architecture (Features 36–39, all verified present)

- `PortalShell` + `PortalCasesPage`/`PortalCasePage` (`frontend/src/pages/
  Portal.tsx`); tracking panel, prescription section, collaboration section
  (`PortalCollaboration.tsx`) wired into the case page.
- Server-side clinic scope (`DentistPortalScope`), blind 404s, portal
  permission ceiling (`portal.read`, `portal.orders.create`).
- Shared UI (`components/ui.tsx`), SSE hook (`useCaseTrackingStream`),
  i18n with Dict type forcing 4 locales (fa/en/ar/de), RTL via
  `document.dir`.

## 4. Existing branding foundations

**None.** No OrganizationProfile/Theme/Logo/Domain/EmailBranding entity,
table, endpoint, or UI string exists. Greenfield feature on existing rails.

## 5. Asset storage (reuse target for logos)

- `DigitalAsset` (OrgId, FileName, ContentType, SizeBytes, Sha256,
  StorageKey, Version, IsDeleted, RowVersion) + `CaseAssetLink`.
- `DigitalAssetService.UploadAsync` (staff, `assets.upload`) and
  `UploadPortalAsync` (clinic): hardened pipeline — config allowlist
  (`FileStorageOptions.AllowedContentTypes`), byte cap, signature sniffing
  in `LocalFileStore`, tenant-prefixed keys, soft delete.
- PNG/JPEG supported; **SVG is not in the pipeline** (no sanitizer
  anywhere) → logos are raster-only by construction; SVG is rejected.
- Logo references will be DigitalAsset ids (org-scoped, revalidated) —
  no new storage, no external URLs.

## 6. Domain and host resolution

**None exists.** Single-host model: API + SPA served together
(`UseStaticFiles` + SPA fallback), no forwarded-headers configuration, no
tenant-by-host logic, no reverse-proxy trust config. Custom domains therefore
cannot be *activated* (no TLS/routing automation) — verification lifecycle
is implemented honestly up to Verified; Active is gated behind an explicit
infrastructure capability flag that stays OFF. Host-header spoofing is
mitigated by design (no host-based trust anywhere).

## 7. Email infrastructure

**No provider, no HTML templates.** `IUserTokenSender` with `FileDevInbox`
(dev file outbox) and `LoggingSender` (prod, delivery=manual). Only
transactional token emails exist (invite/reset/confirm), plain text.
Email branding = org-aware branded *content* in these existing messages +
preview endpoint. No custom sender domains (documented blocker, not built).

## 8. Permission model

- `PermissionCatalog.All` (code-normative) + `PortalCeiling`
  (`portal.read`, `portal.orders.create`); owners hold implicit all
  (`MembershipContext.Has`). Roles via `RoleService`; unknown strings
  rejected. Plan: add `branding.read`, `branding.manage` (staff-only,
  outside the portal ceiling).

## 9. Audit infrastructure

- `IAuditWriter` + audit read/export endpoints; collaboration/feature work
  already writes through it. Reused for branding events (no new audit).

## 10. Theme and localization architecture

- Frontend theme is user-local (light/dark/system + fixed accent set,
  localStorage, `[data-theme]`/`[data-accent]`). Backend owns no theme.
  Plan: org brand tokens → CSS custom properties under a `data-brand`
  scope, validated server-side; user prefs stay separate and subordinate.
- i18n: `strings.ts` + per-feature files; new `portalBrandingStrings.ts`.

## 11. Migrations and database state

- Head `M116`; history verified on test DBs. Next: `M117_OrganizationBranding`
  (new `branding.OrganizationBrandings` + `branding.OrganizationDomains`
  tables, additive, unique (OrgId) and unique (HostLower)).
- No destructive operations; test DBs only (`*test*` name gate in E2E specs).

## 12. Tests and verification commands

- `dotnet test tests/DentalLab.IntegrationTests` with
  `DentalLab_TestConnection` → Mp26; `dotnet test tests/DentalLab.UnitTests`;
  `dotnet test tests/DentalLab.ArchitectureTests`; frontend `npm run
  typecheck`, `check:i18n`, `vite build`; Playwright `e2e/mp*.spec.ts`
  against `start-e2e-stack.ps1` (Api 5299 + Web 5290, E2E DB).
- Last verified state: full integration 757/757 (Feature 39 close).

## 13. Reusable components

ReviewSession engine, DigitalAsset pipeline, NotificationService, audit,
SSE broker, portal scope/visibility patterns, `ValidationFilter<T>`,
`ProblemFactory`, `useApi`, ui kit, i18n.

## 14. Missing components (all of Feature 40)

Branding profile + lifecycle, logo workflow, color/contrast validation,
public resolution, domain lifecycle + DNS verification seam, email content
branding + preview, portal provider + settings UI, permission additions.

## 15. Conflicts and risks

- Single-host deployment ⇒ domain *activation* externally blocked (honest
  Pending/Verified states, Active gated).
- No email provider ⇒ sender-domain auth blocked; content branding only.
- No SVG sanitizer ⇒ raster-only logos.
- No CSP header today (deliberate, documented) ⇒ branding must not need
  inline scripts; CSS variables only.
- Owner-implicit permissions vs role-based `GetPermissionsAsync` (Feature 39
  lesson: check `IsOwnerAsync` too).

## 16. Implementation decisions

- Two tables, typed columns (no JSON blobs): brandings (draft+published in
  one row with versions + RowVersion) and domains (lifecycle + challenge).
- Permissions: `branding.read`, `branding.manage`.
- Public branding: authenticated portal endpoint for caller's org (no
  anonymous endpoint — avoids enumeration; auth pages keep platform identity).
- Email preview: text rendering of branded token-email content, synthetic data.
- Frontend: `BrandingProvider` (per-org, clears on switch/logout) + settings
  page under org governance routes + portal shell consumption.

## 17. Assumptions requiring verification (all verified above)

- No existing branding schema: verified by grep (none).
- No host/trust infra: verified (no forwarded-headers, single host).
- No email provider: verified (senders are file/log only).
- Store allowlist model: verified (`FileStorageOptions`).
