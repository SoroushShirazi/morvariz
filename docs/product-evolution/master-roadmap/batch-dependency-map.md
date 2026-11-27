# Batch Dependency Map

Chain (each row blocks the next row's dependent work, not necessarily its read-only discovery):

- 58 (recorded result) → 59 (needs only the record; P1-01 closure NOT required for synthetic staging).
- 59 (isolated staging + rollback proof) → 60 discovery may run early ONLY if it touches no staging areas (code inventory is read-only — allowed in parallel with 59 execution with care; implementation waits for 59's environment).
- 60 (service/method truth) → 61 (workflow fixes use 60's catalog; 61 MUST NOT start fixes before 60's inventory of the touched area).
- 61 (verified workflows) → 62 (automation acts only on verified workflows).
- 61 + 62 → 63 (entitlements need the real product + usage model).
- 59 (deployment proof) + 61 (workflow truth) → 64–70 tracks (each gated on its own evidence review; none may be pulled forward).
- 70 requires: 59 staging evidence + 60–69 recorded results + open-decision review.

Cross-cutting gates: no batch may modify `DentistPortalScope` filtering, query filters, authZ middleware, or retention behavior without its own proven alternative + tests. No two batches may edit the same service files concurrently (single-threaded execution assumed).
