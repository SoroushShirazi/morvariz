# Test Plan — Cross-Module + Patient E2E (maps to prompt §19 scenarios)

## Conventions (already proven)

- Isolated stack (`Test_E2E`, :5399/:5392x) with `E2E_RUN_TAG` namespacing; dev-inbox
  for email tokens; 429-aware seed helpers; viewport matrix desktop+mobile; zero
  console-error assertions; per-suite logs. No test data in Dev, ever.

## Cross-module integration tests (backend, new — mirror prompt §10 list)

1. Patient registration → clinic connection → visibility scoping.
2. Connection → record visibility on/off (publish/unpublish consented record).
3. Dentist case create → lab produce → patient-visible progress only.
4. Delivery → treatment completion → reminders scheduled.
5. Document publish → patient view → revoke → denied + audit entry.
6. Invoice → patient view → (sandbox) payment → reconciliation → receipt.
7. AI ask scoped to patient context; cross-patient prompt → denied/empty.
8. Family delegation grant → scoped access → revoke → denied.
9. Multi-clinic patient: data never crosses clinics.
10. Concurrent booking race → single winner, no double-book.
11. Denied/expired/invalid tokens, tampered URLs, wrong-tenant IDs → blind 401/404.
12. Scheduler + outbox idempotency under retry (no duplicate side effects).

## Patient E2E journeys (prompt §19 A–G, staged after backend)

A. New patient: register → verify → onboard → connect → dashboard → book → confirm.
B. Treatment plan: dentist publishes → patient notified → reviews → asks → dentist replies → consent → schedule.
C. Lab tracking: order → accept → CAD → QC → dispatch → clinic receipt → patient progress subset.
D. Document + consent lifecycle with revocation.
E. Family delegation with boundary checks.
F. AI safety: scoped answer, escalation on uncertainty, isolation proof.
G. Sandbox payment: intent → provider callback validation → receipt; duplicate-callback → single charge.

## Verification evidence per feature

Implementation links, API list, migration IDs, test names + results, UI route + screenshots, known limits, residual risks, status (NOT_STARTED → VERIFIED only with all of the above).
