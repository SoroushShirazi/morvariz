# Loading, Error & Empty State Standard (Batch103)

Every critical page: Skeleton (loading) → data | Empty (zero state) → ErrorBox(error, retry) (failure; retry only where safe/idempotent) — the `useApi` triple, verified across pages. Permission-denied/not-found/conflict surface as problem messages (never fake success); stale data never presented as current (refresh-after-mutation; palette aborts superseded queries). No global-only boundary (per-section errors); no swallowed failures; no sample data in product pages.
