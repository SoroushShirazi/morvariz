# Security and Financial Access

## Enforcement points (all pre-existing, all preserved, all tested)
- Route layer: `perm:finance.read` (lists, details, statements, forecast, PDFs) and
  `perm:finance.invoice.issue` / `perm:finance.payment.record` (mutations) — untouched.
- Service layer: same checks re-applied per method (`FinanceService` L35/126/151/184/
  262/294/388/399); org-scope re-checks on case/clinic/payment reads; blind-404s for
  foreign ids (proven by `CrossOrganization_Access_Is_Blind_NotFound` + new endpoint tests).
- Suspended orgs: reads allowed, writes blocked via `EnsureWritableAsync` (mutations only).
- No finance data in errors: `GlobalExceptionHandler` maps conflicts to generic 409 text;
  `ProblemFactory` shapes carry codes, never amounts or PII.

## Batch70 surface review
- New UI calls only already-authorized endpoints; the command center adds no new route.
- CSV export reuses the authorized list query (same filters, same org pin) — exports follow
  on-screen authorization exactly; formula cells are quoted, never evaluated.
- Recipient/actor names resolve through the roster with id-prefix fallback (no `users.read`
  bypass); no bank identifiers exist in this system and none are displayed.
- Workbench shows no finance data (no new leak surface); notification rules unchanged.

## Test evidence
- Pre-existing: `Member_Without_Finance_Permissions_Is_Forbidden`,
  `CrossOrganization_Access_Is_Blind_NotFound`, audit persistence tests.
- New (`FinanceReportingTests`): pleb forbidden on search + statement; foreign-case blind
  404; anon 401 on invoices/statement; foreign-org 403; unknown-status 422.
