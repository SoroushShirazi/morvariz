# Feature 40 — API-CONTRACT.md

Base: `/api/v1`. Errors follow the existing `problem+json` contract
(`ProblemFactory`); unknown/foreign ids are blind 403/404 per repo
convention (org mismatch → 403, unknown resource → 404).

## Staff (org-scoped, `perm:branding.*`)

| Method | Route | Auth | Body → Result |
|---|---|---|---|
| GET | `/orgs/{orgId}/branding` | branding.read | draft view (auto-initialized, never 404) |
| PUT | `/orgs/{orgId}/branding/draft` | branding.manage | full draft DTO + ExpectedDraftVersion → draft (409 stale, 422 invalid) |
| POST | `/orgs/{orgId}/branding/validate` | branding.read | `{errors[], warnings[], canPublish}` (no mutation) |
| POST | `/orgs/{orgId}/branding/publish` | branding.manage | `{expectedDraftVersion}` → snapshot (409 stale, 422 blocking errors) |
| GET | `/orgs/{orgId}/branding/publications` | branding.read | `[{version, publishedAtUtc}]` newest-first |
| POST | `/orgs/{orgId}/branding/logos?variant=&expectedDraftVersion=` | branding.manage **+ assets.upload** | multipart file → draft with logo ref (422 bad type/size/dims) |
| DELETE | `/orgs/{orgId}/branding/logos/{variant}?expectedDraftVersion=` | branding.manage | clears ref only (bytes never deleted here) |
| GET | `/orgs/{orgId}/branding/logos/{variant}/content` | branding.read | draft logo bytes (for preview) |
| GET/POST | `/orgs/{orgId}/branding/domains` | read / manage | list / `{host}` → 201 pending + challenge |
| POST | `.../domains/{id}/verify` | branding.manage | real DNS check → Verified or Failed + reason |
| POST | `.../domains/{id}/activate` | branding.manage | 409 (infra not provisioned) unless flag on |
| POST | `.../domains/{id}/disable` | branding.manage | `{reason?}` → Disabled |
| DELETE | `.../domains/{id}` | branding.manage | Removed (Active must be disabled first) |
| GET | `/orgs/{orgId}/branding/email/preview?template=&lang=&draft=` | branding.read | `{subject, body, lang, source}` synthetic, never sends |

Validation: FluentValidation (lengths, required) + service rules (hex,
theme, asset, concurrency). Validators registered in Program.cs.

## Portal (clinic)

| Method | Route | Auth |
|---|---|---|
| GET | `/portal/branding` | portal.read (own org) or branding.read; published or safe fallback; 403 if Host resolves to another org |
| GET | `/portal/branding/logos/{variant}/content` | same; published bytes only (draft never served) |

Anonymous access: none (no public endpoint; auth pages keep platform identity).

## DTO hygiene

- Staff draft: internal ids (asset ids, version counters) — staff-only.
- Published portal view: display fields + logo **refs** (assetId only);
  `UpdatedBy`/`PublishedBy` membership ids never leave the server
  (history shows versions + timestamps; actors via audit export).
- Domain views: challenge name/value only while Pending/Failed (needed for
  setup); never on Verified/Active/Removed and never publicly.
- No verification secrets in logs; no stack traces to clients.
