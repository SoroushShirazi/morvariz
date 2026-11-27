# API Contract & Compatibility Audit (Batch97)

- Conventions hold: `/api/v1/...` prefix, org-anchored routes, `perm:*` policies, validated DTOs (FluentValidation + `ValidationFilter`, 422 validation shape), problem+json errors with code + correlationId, pagination `{items,total}` with pageSize caps, ISO dates, decimal precision preserved (M83b), per-currency amounts (never converted).
- Versioning: partner surface versioned in path (`/partner/v1`); internal APIs unversioned but additive (no breaking renames found; endpoint names deduplicated in Batch96).
- No duplicate endpoints (route+verb unique; `ListSaasSubscriptions` vs partner `ListSubscriptions` resolved). No unbounded lists found (caps 5–200; `get` helper uses pageSize 5).
- No internal entities exposed on V1 (narrow `*V1` projections; drafts filtered). Idempotency: SHA-256 keys + filtered unique indexes (partner callbacks, outbox EventId, deliveries). Concurrency: RowVersion→409. Files stream via `apiDownload/apiUpload`.
- Contract tests: `PartnerContractTests` (unit) + backend suite 559 green. No breaking change in this batch (frontend-only edits + 1 additive test spec).
