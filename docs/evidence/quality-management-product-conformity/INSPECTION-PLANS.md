# Phase 35 — Inspection plans, criteria and evidence

## Reused plan model

`QualityTemplate` owns lifecycle; `QualityTemplateRevision` stores immutable
checklist JSON. Inspections stamp `(TemplateId, TemplateRevisionNumber)` and
cannot silently move to a newer revision. Only a `Released` template may stamp a
new inspection; the revision must be the current revision.

## Typed criteria (implemented)

Each template item now supports, backward-compatibly:

```json
{
  "code": "dim",
  "text": "Dimension",
  "requiresEvidence": false,
  "resultType": "check | numeric | categorical | text | document",
  "unit": "mm",
  "min": 1,
  "max": 10,
  "allowedValues": ["A1", "A2"],
  "method": "Fixtures method",
  "source": "Approved document / test fixture reference",
  "required": true
}
```

Validation rules:

- `numeric` requires a unit, at least one of `min`/`max`, and a named source.
- `categorical` requires `allowedValues` and a named source.
- `check`/`text`/`document` may not carry numeric/unit/allowed fields.
- `min` cannot exceed `max`; min/max are inclusive.
- Existing items without new fields remain valid `check` items, required by
  default.

No numeric tolerance, AQL value, clinical limit or severity scale is supplied by
the platform. Test fixtures are explicitly labelled as such.

## Result recording and evaluation

- `QualityObservationService` validates observations against the pinned revision.
- An item must be a characteristic in the plan; free-form items are rejected for
  planned inspections.
- Numeric values accept Latin, Persian and Arabic digits and normalize them before
  storage/evaluation; the criterion unit is still required.
- Numeric/categorical observations get a computed Pass/Fail result; a supplied
  contradictory result is rejected.
- `InspectionCriteriaPolicy` evaluates all required characteristics:
  - Missing required result → Missing/blocking.
  - Unit mismatch or unparsable numeric value → Invalid/blocking.
  - Out-of-range numeric or disallowed categorical value → Fail.
  - Required evidence absent → blocking.
  - Optional missing criterion → Skipped.
- Review approval is blocked by missing/invalid/evidence problems. A `Pass`
  inspection cannot be approved when any criterion fails; the inspector must
  record a corrected inspection (history is preserved).

## Workspace and review

The Quality Center has:
- **Inspection execution**: case → released plan → inspection → criteria table →
  observation entry → evaluation status.
- **Inspection review**: pending queue → note → approve/reject/request changes.

## Still missing

- Sampling plans, sample identity, AQL/sample-size rules.
- Measurement instrument reference/calibration linkage.
- Customer-specific criteria conflict resolution and source document approval
  workflow.
- In-process/Traveler operation gates and incoming supplier inspection.
- Structured dimensional result types beyond the generic numeric field.
