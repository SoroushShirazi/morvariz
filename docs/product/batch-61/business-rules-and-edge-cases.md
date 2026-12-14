# Business Rules & Edge Cases (Verified Outcomes)

Duplicate submissions: create endpoints are not idempotent by key EXCEPT payments (`IdempotencyKey` + UQ, race-tested), reservations (`OpKey`), jobs (`TenantId+Key`) — duplicates elsewhere create distinct rows with duplicate-suspicion warnings where applicable (verified intended, not a defect).
Concurrent updates: RowVersion conflicts → 409 with retry guidance (tested: payments, reservations, task start, chart lines).
Stale versions: blind-404 on re-fetch patterns; no lost-update path found.
Unauthorized transitions: 403/404 per matrix (tested incl. portal scope).
Cross-tenant access: blind 404 everywhere tested; no oracle.
Suspended orgs: writes 403, reads OK incl. Batch 52/57 additions (re-tested green).
Missing related entities: all link validations return 404 before mutation (asset-link, roster, clinic, order-line).
Deleted/inactive users: membership status checks on assignment; invalid → validation error, never silent.
Invalid ownership: org/case/task ownership re-checked per call (verified pattern).
Failed jobs: exp backoff → dead-letter with classification; no silent loss (verified).
Partial persistence: single-UoW per mutation; serializable only for receipt-match (verified); no partial-commit path found.
Repeated retries: idempotent where retried by clients (above); non-idempotent creates are explicit user actions with visible results (no auto-retry in UI).
Unexpected exceptions: `GlobalExceptionHandler` → problem+json, no secrets/PII/stack (verified + leak-tested).
Invalid workflow order: terminal/deleted guards + state preconditions tested per machine.
Missing required data: 422 with field errors (verified across intake/forms/import).
Unknown-domain items (clinical thresholds, material specs, manufacturing tolerances, regulatory rules): NONE invented anywhere — where a rule would be needed it is marked DECISION REQUIRED (none blocking current scope).
