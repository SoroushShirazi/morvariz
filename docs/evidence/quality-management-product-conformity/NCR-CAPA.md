# Phase 35 — NCR and CAPA status

## Existing NCR model (reused)

`Nonconformance` is grounded in a failed `QualityInspection` and cannot be created
from a passing inspection. It records Case, inspection, optional task/operation,
equipment reference, material movement, category, title, description, evidence,
reporter, owner, rework task, resolution note and idempotency key.

Lifecycle is linear:

```
Open → UnderInvestigation → ActionRequired → InRework
     → AwaitingVerification → Resolved → Closed
```

Guards include: rework task required before `InRework`; rework must be completed
before `AwaitingVerification`; a passing reinspection after rework is required
before `Resolved`; Resolved/Closed require `quality.override`.

## Existing investigation/CAPA model (reused)

- `QualityInvestigation` separates findings from cause and cause status
  (`Unknown`, `Possible`, `Confirmed`). A non-confirmed cause needs reviewer
  sign-off to close.
- `CorrectiveAction` supports owner, due date, completion, verification and
  closure. Verification requires a different person and `capa.manage`.
- `ICorrectiveActionStore.ListOpenAsync` supports overdue/quality metrics.

## Phase 35 effectiveness review (implemented)

`CapaEffectivenessReview` is an append-only record of an independent judgement:

- Plan/method and observation window are user-supplied; the platform supplies
  no threshold, sample size, recurrence rule or default window.
- Result is `Effective`, `PartiallyEffective`, `Ineffective` or `Inconclusive`.
- The reviewer must differ from the responsible person and the implementation
  verifier, and must hold `capa.manage`.
- Evidence, when supplied, must be a case-linked document.
- The latest result is mirrored on `CorrectiveAction` for gating; prior reviews
  remain in `quality.CapaEffectivenessReviews`.

## Phase 35 release dependency

Open NCRs block product release. Corrective actions that are Open or Completed
block release as unverified. Verified/closed actions also block release unless
their latest independent effectiveness result is `Effective`
(`capa-effectiveness` readiness check). Verification is not effectiveness, and
closing an action now requires an Effective review.

## Still missing

- Explicit containment actions separate from holds.
- Disposition, deviation/concession, scrap/return-to-supplier command flows.
- CAPA follow-up/reopen linkage for an Ineffective/PartiallyEffective result and
  recurrence-trend analytics.
- Preventive actions as a distinct record.
- Root-cause methods/frameworks beyond free-text findings/cause.
- Supplier corrective-action requests and complaint/audit sources.

These are documented as Phase 35 continuation work, not claimed as implemented.
