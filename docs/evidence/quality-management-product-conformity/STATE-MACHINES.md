# Phase 35 — State machines

## Inspection review

```
PendingReview ──Approve────────► Approved
PendingReview ──Reject─────────► Rejected
PendingReview ──RequestChanges─► ChangesRequested
ChangesRequested ──Approve─────► Approved
ChangesRequested ──Reject──────► Rejected
Approved / Rejected ───────────► terminal for review
```

Inspection *execution* state is unchanged: a `QualityInspection` row is created
with a Pass/Fail verdict. Review status is separate. Legacy rows from before
M112 default to `PendingReview`; no historical approval was fabricated.

## Criterion evaluation (read-time)

```
No observation, required   → Missing  (blocks review approval)
No observation, optional   → Skipped  (does not block)
Invalid numeric/unit/result→ Invalid  (blocks review approval)
Value outside min/max      → Fail     (blocks Pass-verdict approval)
Categorical not allowed    → Fail     (blocks Pass-verdict approval)
Required evidence absent   → Missing  (blocks review approval)
Within criterion           → Pass
```

An inspection with a `Pass` verdict cannot be approved if any criterion is Fail;
the inspector records a corrected inspection. A failed inspection may still have
its failed result reviewed/approved. Criteria are evaluated against the pinned
revision; historical results are not rewritten.

## Product quality release

```
Readiness: Ready / ReadyWithWarnings → Request → Pending
Pending ──Approve after re-evaluation──► Approved
Pending ──Reject with note────────────► Rejected
Approved ──authorized restriction─────► Restricted
Rejected / Restricted ────────────────► no further decision in this slice
```

- Only one Pending request is reused per Case.
- An Approved release blocks a new request.
- Restriction preserves the original approval and adds reason/actor/time.
- Shipment status is not changed by any transition.

## Release readiness checks

`case-identity`, `production`, `final-inspection`, `inspection-review`,
`inspection-evidence` (when a template is pinned), `nonconformances`,
`quality-holds`, `corrective-actions`, `capa-effectiveness`.

Decision precedence: any Blocked → Blocked; else any Unknown → Unknown; else any
Warning → ReadyWithWarnings; else Ready.

## NCR / CAPA existing machine (unchanged)

```
Open → UnderInvestigation → ActionRequired → InRework
     → AwaitingVerification → Resolved → Closed
```

Investigation closure requires findings and either a confirmed cause or reviewer
sign-off. Corrective actions: Open → Completed → Verified → (independent
effectiveness review) → Closed. Closing requires the latest effectiveness result
to be Effective. The reviewer must differ from both the responsible person and
the implementation verifier. Ineffective, PartiallyEffective, Inconclusive or
unreviewed actions remain unclosed and block release. Prior reviews are retained;
automatic follow-up/reopen is not implemented.
