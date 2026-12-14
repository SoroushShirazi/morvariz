# API Client & State Management Review (Batch100)

Single client owns: base URL, bearer (memory-only) + silent refresh (single-flight), CSRF bootstrap, locale headers, problem+json parsing (`ApiError.problem.code`), 401→refresh→retry once, `api/apiUpload/apiDownload`. No scattered HTTP (verified: only static-asset fetches outside). No generic-abstraction bloat; endpoint semantics stay visible at call sites (`/orgs/${orgId}/...`). Correlation IDs echoed and surfaced. No changes needed.
