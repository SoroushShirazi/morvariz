# Feature 40 — ARCHITECTURE.md

## Domain model

- `OrganizationBranding` (draft, 1:1 OrgId): display/short/welcome text,
  four logo asset refs, three hex colors, theme mode, email identity +
  footer + accent flag, `DraftVersion`, `PublishedVersion`, `PublishedId`,
  audit stamps, `RowVersion`. `branding` schema.
- `OrganizationBrandingPublication` (immutable snapshots): full field copy
  + `Version` + published audit. Published = latest version row.
- `OrganizationDomain`: `HostLower` (globally unique), lifecycle status,
  challenge token + expiry + attempts, audit stamps, `RowVersion`.
- All cross-entity links are Guid refs re-checked by services (ADR-0008 —
  no cross-schema FKs). Owner: `OrgId` everywhere; membership scope
  revalidated per request.

## Configuration lifecycle

Draft (edited, versioned, validated on demand) → validate (errors block,
warnings advise) → publish (atomic: insert snapshot + bump draft pointers
in one UoW) → resolve published-or-fallback. Concurrency: expected-version
check + `RowVersion`; stale writes get 409, never silent overwrites.
Restore = new publication (history preserved; no destructive rollback).

## Branding resolution

- Staff settings: draft + validate + publish + history (branding.read/manage).
- Portal: `GetPublishedForPortalAsync` (portal.read own org, or
  branding.read) → published hydrated (missing/deleted assets nulled) or
  platform fallback (`IsFallback`, org legal name, no colors/logo).
- Host safety: `BrandingHostResolver` resolves Active domains only; portal
  endpoint ignores untrusted Host for content and 403s when the host maps
  to another org. No anonymous endpoint (avoids enumeration; auth pages
  keep platform identity).

## Portal integration

`BrandingProvider` (per portal shell): loads published branding, applies
validated hex tokens as scoped CSS variables under `data-brand`, forces
light theme only inside the portal wrapper when the org enforces it,
downloads the published primary logo as an object URL (fallback: text
identity). Clears everything on unmount/org change. User theme prefs stay
separate and subordinate to safety constraints.

## Email integration

Shared `BrandedEmailComposer` (subject/body, fa/en, masked tokens) +
preview endpoint (draft/published/fallback, synthetic data, never sends).
The only org-aware email in the system — invitation — carries the published
display name via the existing `IUserTokenSender.OrgName` parameter
(best-effort, LegalName fallback). No sender-domain behavior (no provider).

## Domain lifecycle

Draft → Pending (+challenge) → Verified | Failed → Disabled → Removed;
Active gated behind `Branding:CustomDomainActivationEnabled` (off: honest
409). Verification performs a real DNS TXT lookup (`IDnsTxtResolver`,
8s timeout, attempt cap 5, 48h expiry); wrong/missing records and timeouts
record Failed with the reason. Uniqueness enforced in app + unique index
(concurrent claim → 409, no enumeration).

## Security boundaries

Server-side gates on every mutation (branding.read/manage, org scope,
asset revalidation); membership ids never leak to portal projections;
notification-free design (audit only); no custom CSS/HTML/JS anywhere;
raster-only logos; CSP untouched (no new requirements); cache: no shared
caches (API is no-store; provider state is per-component).
