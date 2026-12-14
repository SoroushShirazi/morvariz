# Feature 40 — DATA-MODEL.md

Schema `branding` (new). No cross-schema FKs (ADR-0008): `OrgId`/`AssetId`
are Guid refs re-checked by services. Tenant isolation via global query
filters (`OrgId == CurrentTenantId`) + per-request org checks.

## OrganizationBrandings (draft, 1:1 Org)

| Column | Type | Notes |
|---|---|---|
| BrandingId | uniqueidentifier PK | |
| OrgId | uniqueidentifier, **unique index** | one draft per org |
| DisplayName | nvarchar(120), required | defaults to org LegalName on init |
| ShortName | nvarchar(24), null | |
| WelcomeText | nvarchar(500), null | plain text, output-encoded |
| PrimaryLogoAssetId / DarkLogoAssetId / CompactLogoAssetId / FaviconAssetId | uniqueidentifier, null | DigitalAsset refs, org revalidated |
| PrimaryColor / SecondaryColor / AccentColor | char(7), null | normalized `#rrggbb` |
| ThemeMode | nvarchar(16) | `Light` \| `System` only |
| EmailDisplayName | nvarchar(120), null | |
| EmailFooterText | nvarchar(500), null | |
| EmailUseBrandAccent | bit | reserved for future colored email headers |
| DraftVersion | int | optimistic concurrency vs ExpectedDraftVersion |
| PublishedVersion | int | last published version (0 = none) |
| PublishedId | uniqueidentifier, null | latest snapshot id |
| UpdatedAtUtc / UpdatedByMembershipId | | audit |
| RowVersion | rowversion | concurrency |

## OrganizationBrandingPublications (immutable snapshots)

Same brand columns + `Version` (int), `PublishedAtUtc`,
`PublishedByMembershipId`. Unique `(OrgId, Version)`. Rows are never
updated; publication = one insert + draft pointer update in one UoW.

## OrganizationDomains

| Column | Type | Notes |
|---|---|---|
| DomainId | uniqueidentifier PK | |
| OrgId | uniqueidentifier, index (OrgId, Status) | |
| HostLower | nvarchar(253), **globally unique index** | normalized: lowercase, punycode, no trailing dot |
| Status | nvarchar(16) | Draft/Pending/Verified/Active/Failed/Disabled/Removed |
| ChallengeToken | nvarchar(128) | base64url 32B; public by design (lives in DNS) |
| ChallengeExpiresAtUtc | datetimeoffset | TTL 48h |
| AttemptCount / LastAttemptAtUtc / LastAttemptResult | | rate cap 5, honest failure reasons |
| VerifiedAtUtc / DisabledAtUtc / DisabledReason | | lifecycle stamps |
| CreatedAtUtc / UpdatedAtUtc / RowVersion | | audit + concurrency |

## Migration M117_OrganizationBranding

Additive: `EnsureSchema("branding")`, 3 `CreateTable`, 4 indexes. Applied
to `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_E2E`; existing data
untouched (new tables only). Rollback: drop tables (no data loss risk —
only branding rows, reconstructible from audit).
