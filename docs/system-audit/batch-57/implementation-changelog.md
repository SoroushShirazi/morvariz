# Implementation Changelog (Batch 57 — One Fix + One Test)

Classification: FIXED (reproduced → root-caused → minimal fix → regression-tested)

- `src/DentalLab.Application/Cases/CaseService.cs` (`AddNoteAsync` 7-arg overload): added `EnsureWritableAsync` guard (perm → writable → rest), completing REQ-ORG-01 across the service (12/12 mutating methods guarded; 4-arg overload delegates, covered). Root cause: notes were added after the guard convention without the check (Batch 52 swept 5 other services; this was the remaining gap, found by Batch 57 method-level re-audit).
- `tests/DentalLab.IntegrationTests/StabilizationRegressionTests.cs`: +`Suspended_Org_Blocks_Case_Note_Writes_Keeps_Reads` (failed pre-fix with success-instead-of-forbidden; passes post-fix; reads preserved).
- Docs: 48 files under `docs/system-audit/batch-57/`. No migrations, no subsystems, no policy/business-rule changes, no secrets, no commits/pushes, no deletions. Dev DB untouched.
