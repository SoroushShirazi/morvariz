# Feature 42 — API Contracts

All routes are authenticated; mutations additionally require permission policies (`perm:…`) plus service-level actor checks. Cross-org ids answer 404 (never existence leaks). Errors are RFC-9457 problem+json with `code` + `correlationId`.

## Commercial routes (`CommercialEndpoints.cs`)

| Method + path | Permission | Purpose |
|---|---|---|
| POST `/orgs/{orgId}/commercial/evaluate` | pricing.read | Authoritative quote + breakdown |
| POST `/orgs/{orgId}/commercial/simulate` | pricing.read | Non-persistent simulation (`isSimulation: true`) |
| GET/POST `/orgs/{orgId}/commercial/rules` | read / manage | Rule list / create |
| PUT `/commercial/rules/{id}` · POST `/commercial/rules/{id}/status` | manage | Update / activate-archive |
| GET/POST `/orgs/{orgId}/commercial/contracts` | read / manage | Contract list (clinic filter) / create |
| GET `/commercial/contracts/{id}` | read | Detail + lines + versions |
| POST `/commercial/contracts/{id}/status` · `/amend` · `/lines` | manage | Lifecycle / versioned amendment / draft-only line upsert |
| GET/POST `/orgs/{orgId}/commercial/discounts` | read / manage | Discount list / create |
| PUT `/commercial/discounts/{id}` · POST `…/status` | manage | Update / activate-archive |
| GET/POST `/orgs/{orgId}/commercial/negotiations` | read / manage | List (clinic filter) / propose |
| POST `/commercial/negotiations/{id}/submit` | manage | Submit (auto-approve or PendingApproval) |
| POST `/commercial/negotiations/{id}/approve` · `/reject` | approve | Decision (reject needs reason) |
| POST `/commercial/negotiations/{id}/revoke` | manage | Close window + supersede |
| GET `/orgs/{orgId}/commercial/history?itemId=&clinicId=` | read | Append-only price timeline |
| GET/POST `/orgs/{orgId}/commercial/price-changes` | read / manage | Change list / create (draft + lines) |
| GET `/commercial/price-changes/{id}` | read | Detail with computed approval-required + max increase |
| POST `…/{id}/submit` · `/approve` · `/reject` · `/cancel` · `/apply` | manage/approve | Lifecycle; apply is idempotent |
| GET `/orgs/{orgId}/commercial/approvals?status=` | read or approve | Pending inbox + decisions |
| GET/POST `/orgs/{orgId}/commercial/approval-policies` | read+approve | Policy list / create |
| PUT `/commercial/approval-policies/{id}` | approve | Update |
| GET/POST `/orgs/{orgId}/commercial/assignments` | read / manage | Assignment list / create (overlap → 409) |
| POST `/commercial/assignments/{id}/end` | manage | Close window (half-open) |
| GET `/orgs/{orgId}/cases/{caseId}/commercial-preview` | finance.read + pricing.read | Case estimate (labelled `isEstimate`) |

## Validation

FluentValidation per request (mirrors service guards): names 2–200, currencies 3-letter, windows valid, prices 0…999,999,999, discount % (0,100], stacking ∈ {None,BestOnly,All}, scopes valid JSON string arrays. Invalid scopes are never silently permissive.

## Authorization summary

`pricing.read` (all reads + evaluate/simulate/history), `pricing.manage` (rules, contracts, discounts, negotiations propose/submit/revoke, changes create/submit/apply/cancel, assignments), `pricing.approve` (all decisions + policy management), `finance.read` + `pricing.read` (case preview). No new permission strings were added to `PermissionCatalog`.
