# Feature 37 — CONTINUATION.md

## Repository checkpoint

- Branch `master`, HEAD `0fc46e3ff2780470659eda814420f5b75d702f28`.
- Feature 37 (and earlier Phase 36) changes remain **uncommitted**; nothing
  was committed or pushed. Unrelated user modifications are preserved.
- Migration added: `20261110075115_M115_CaseAssetPortalVisibility`
  (applied to `DentalLabOs_Test_Mp26`, `DentalLabOs_Test_Mp33_E2E`; also
  advanced the shared `DentalLabOs_Test` from M111 non-destructively).
  `DentalLabOs_Dev` untouched at M103.

## Completed (Feature 37)

All eleven roadmap capabilities implemented and tested (REQUIREMENT-MATRIX.md
= “Implemented and tested” for all rows). Evidence:
Unit 468 passed · Integration 738 passed · Architecture 10 passed ·
Browser E2E `mp37-evidence.spec.ts` 2 passed · 7 screenshots.

## Remaining optional hardening (not blockers)

1. DB-level per-source timeline cursors (currently in-memory cap 2000).
2. Bulk tracking summary for the portal case list (detail projection only).
3. Multi-instance SSE backplane (REST snapshot already reconciles).
4. Email/SMS delay provider once credentials exist.
5. Feature 36 `Onboarding`-account gating decision (upstream, documented in
   Phase 36 docs).

## Next roadmap work

**Feature 38 — Digital Prescription Experience** starts from this state. Its
first step is verifying the existing prescription-like surface: the portal
order wizard (`frontend/src/pages/PortalOrder.tsx`), `Case`/`CaseLine`
structured fields (`ShadeSystem`, `ImplantSystem`, `ImplantComponentRef`,
`ProsthesisGroupId`, `UnitRole`, `NumberingSystem`, `PatientRef`),
`CaseService.CreateAsync/UpdateDraftAsync/CorrectSubmittedIntakeAsync/
ReviseAsync`, catalog/price snapshots, intake extraction/candidates/
clarifications, and the `Odontogram`/`ToothDetail` chart components — then
extending that owner workflow rather than creating a parallel prescription
aggregate.
