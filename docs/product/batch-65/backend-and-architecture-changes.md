# Backend & Architecture Changes (Batch65)

Production code: NONE. No service, entity, migration, endpoint, or DI changes. No Dev writes or migrations; Test DB used only by the documented harness.

Test-only additions (2 new files, existing project, isolated harness):
- `tests/DentalLab.IntegrationTests/TaskStartHttpConflictTests.cs`: full HTTP path register→confirm→login→org→clinic→item→case→submit→accept→task→start(200)→start(409 `conflict`)→list asserts single `InProgress`. Proves the ProblemFactory `"conflict"→409` mapping over the wire (Batch64's source-only gap closed).
- `tests/DentalLab.IntegrationTests/AuthMembershipScopeTests.cs`: memberless token → 401 `authentication.failed` on org read; anonymous → 401; post-org login (single membership, `requiresSelection:false`) → 200. Locks the Batch63/64 token-scope contract at HTTP level.

Results (current tree): new tests 2/2 PASS; full integration 370/370 (366 historical + 4 new: 2×Batch64 concurrency + 2×Batch65); unit 77/77; arch 8/8; `dotnet build DentalLab.slnx` 0 warnings 0 errors. The Batch64 `TaskStartConcurrencyTests` (2/2) was re-run green as part of the 370.

Kestrel 401 follow-up: auth sources re-verified unchanged since Batch58 (`git log`: only pre-existing commits touch `AuthService`; working-tree diff on auth pipeline is zero). No reproducible product defect found → NO code fix (per policy). Regression coverage for the exact question now exists at HTTP level (scope test above). Batch64 classification (UNEXPECTED FAILURE CONFIRMED, layer undetermined) stands; fresh-scratch reproduction remains a future-batch option with JwtBearer logging.
