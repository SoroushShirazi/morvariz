# ADR-0012 — API Versioning, Error Contract, Validation & Pagination

- **Status:** Accepted (URL versioning, RFC-9457 problem+json, keyset-default + mandatory caps, FluentValidation; per-case pagination exceptions need documented reason) · **Date:** 2026-10-19 · **Approved:** owner A8 + A4-validation (M03 gate).
- **Context/Problem:** A future independent frontend + API clients need stable versioning, a machine-readable
  error contract (Master Prompt §14), uniform validation, and pagination that survives large datasets.

## Options
1. URL versioning (`/api/v1/...`) + RFC-9457 `problem+json` with `code` + `correlationId`; FluentValidation;
   keyset pagination default, offset allowed small (proposal). 2. Header/media-type versioning. 3. Ad-hoc errors
   per controller. 4. Offset-only pagination.

## Pros/Cons
- Opt1: + visible/cacheable versions, + uniform client handling, + stable large-list paging; − FluentValidation
  is a new dependency (evaluate vs DataAnnotations in M03).
- Opt2: + clean URLs; − harder to test/cache, weaker tooling.
- Opt3/4: − inconsistent clients / deep-offset meltdowns; rejected.

## Decision (proposal)
Opt1. Contract: HTTP semantics (201+Location on create, 409 concurrency, 422 validation, 404 tenant-blind per
INV-001, 403 authZ, 429 quota); every error = problem+json `{type,title,status,code,detail?,correlationId}`;
validation centralized (request DTOs ≠ domain entities; no mass assignment — allowlisted binding);
filter/sort allowlisted per endpoint; page caps + max page size; long operations → `202 + jobId` polling
(import/export/AI/reports per M01).

## Rationale
Frontend-ready from day one without over-engineering; keyset default prevents the classic large-table cliff.

## Consequences
+ Stable clients; + testable contracts. − Version bumps need deprecation policy (n+1 supported, sunset header).

## Impact on contexts & M01
All API surfaces; M01 SM failure codes (403/404/409/422) become contract tests; portal visibility stays
server-side (ADR-0017).

## Risks & mitigations
Version sprawl → deprecation + sunset headers + OpenAPI per version. Secret/PII in errors → contract test
asserts absence (M03).

## Validation
M03: contract tests (shape/codes/correlation), validation matrix, pagination stability on seeded 100k-row set.

## Needs owner approval
URL versioning scheme; FluentValidation adoption (vs built-in); page-size caps.
