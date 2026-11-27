# API and Input Security Review

Classification: VERIFIED | INFORMATIONAL

- Request validation: `ValidationFilter<T>` + `IValidator` per body-DTO and `*Query` DTO (registered `Program.cs:99-195`); body-less transitions and GET-by-id intentionally omit it (fail-closed via service checks). Mass assignment absent (entities never bound). Unknown JSON fields ignored by `System.Text.Json` default (no `JsonExtensionData` sinks — grep-verified pattern; extra fields cannot set unexposed members).
- Payload bounds: Kestrel + `MultipartBodyLengthLimit = MaxBytes+1MB`, `ValueLengthLimit=4MB`; import `2MiB/1000 rows/32 cols/2000 chars`; portal orders `1–64 lines, qty 1–32`; audit export `200×10=2000`; demand/supplier/finance caps with truncation flags; page `1..200→50`.
- Identifiers: `Guid` route constraints; invalid → 404/422, never SQL (EF parameterized throughout; zero `FromSqlRaw/ExecuteSqlRaw`, zero dynamic `OrderBy` string interpolation — grep-verified; sorting via allowlisted switch expressions).
- Enums/ranges/dates: `Enum.TryParse(..., ignoreCase)` with fallback rejection; ranges validated (`Range` attributes + service guards); timezones presentation-layer only (business timestamps UTC; org `TimeZone` display use).
- Pagination/filter abuse: caps + `AsNoTracking` + projections; no giant Includes (query-count tests per persistence strategy).
- Leakage: `ProblemFactory` maps internals to `unexpected→title`; `GlobalExceptionHandler` logs full server-side, client gets codes + `correlationId`; `OpsService` truncates failure text (500) and never returns connection strings/secrets/tokens/stacks (port contract).
- INFORMATIONAL: `BoolQuery` strict parsing (`true/false/1/0`) avoids truthy-smuggling; CSV formula guard (`=+ -@` → `'…`) shared by audit/finance/import exports.
