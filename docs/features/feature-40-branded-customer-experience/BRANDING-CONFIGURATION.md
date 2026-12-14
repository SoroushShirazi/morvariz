# Feature 40 — BRANDING-CONFIGURATION.md

## Supported fields (closed set)

Identity: `displayName` (1–120, required to publish), `shortName` (≤24),
`welcomeText` (≤500, plain text, output-encoded).
Logos: `primaryLogo`, `darkLogo`, `compactLogo`, `favicon` — DigitalAsset ids
(PNG/JPEG only, ≤2MB, ≥64px shortest side, ≤4096px longest side).
Colors: `primaryColor`, `secondaryColor`, `accentColor` — `#rrggbb` only,
stored lowercase.
Theme: `themeMode` ∈ {`Light`, `System`} (org cannot force dark).
Email: `emailDisplayName` (≤120), `emailFooterText` (≤500),
`emailUseBrandAccent` (reserved).

## Defaults

New org: draft auto-initialized (`displayName` = LegalName, System theme,
everything else empty). Portal with no publication: platform fallback
(org legal name as text, no colors/logo).

## Validation

Backend-authoritative (`BrandingService.ValidateAsync`): length/hex/theme
rules; logo refs must resolve to live org-owned raster images; contrast
advisory (AA 4.5) with accessible alternative suggestions. Errors block
publish; warnings do not (recorded alongside). Frontend checks are hints only.

## Draft / publish

Draft edits bump `DraftVersion`; every mutation sends `ExpectedDraftVersion`
(409 on stale). Publish validates (422 with itemized errors on failure),
inserts an immutable snapshot (`PublishedVersion`+1), and points the draft
at it — one UoW, so readers never see half-published state. Rollback =
republish older values as a new version (history preserved).

## Fallback behavior

Missing logo → text identity (never broken image). Invalid historical
config → last valid publication stays live (draft errors can't unpublish).
Missing asset (deleted upstream) → ref nulled in projections + validation
error on next publish. Disabled org → 403 everywhere. Drafts never leak to
portal/logo/email-preview-public paths.
