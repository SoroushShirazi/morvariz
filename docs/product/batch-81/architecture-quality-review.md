# Batch81 — Architecture Quality Review

Scope: Studio-related code only. No refactors performed — nothing met
the bar of a *confirmed* defect (rule: do not restructure for taste).

Observations (documented, not actioned):

1. `Studio.tsx` (~2900 lines) is a large component, but state is
   cohesive (one workspace) and the 3D engine boundary
   (`ModelViewport` props/handles + pure `studio/` modules) is clean.
   Splitting by panel would be churn without a defect; deferred.
2. `ModelViewport.tsx` reconciliation effect is long but single-purpose
   (incremental sync); overlay ownership is now explicitly tagged
   (`userData.diag`), which resolved the Batch79 diagnostics/measurement
   interference class.
3. No duplicate business logic found: distance/area/angle math lives
   once in `meshAnalysis` (UI + tests share it); Kabsch lives once in
   `alignment.ts`.
4. No circular dependencies: pages → studio/* (pure) + api client;
   services → ports; Domain has no outward refs (spot-checked).
5. Error handling is uniform (Result → problem+json; ErrorBox + retry
   in UI). No second error architecture introduced.
6. Cancellation: `CancellationToken` flows through services per
   convention; frontend `api()` does not thread AbortController into
   fetches (pre-existing; viewer unmount paths tolerate it — noted in
   failure-recovery, not changed).
7. Transaction boundaries: service methods own their `SaveChanges`;
   no distributed transactions; outbox used where the platform
   requires it (audit/history), not invented elsewhere.

Deliberately unchanged. Revisit only with a demonstrated defect.
