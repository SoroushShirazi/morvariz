# Batch84 — Dental Quality Engineering

- Observations: `InspectionObservation` (append-only; item/measured value
  verbatim + unit; optional reference = inspector-configured expectation,
  never a tolerance; result ∈ {Pass,Fail,Info} or unevaluated; evidence =
  case-linked asset, validated like task attachments). `quality.inspect`
  to add, `quality.read` to list.
- Nonconformance: Fail verdict + reason + rework link + observations
  constitute the record; no separate entity (avoids a parallel QC
  system). Root-cause categories and corrective-action workflows are
  human decisions (no invented taxonomy, no ISO 13485 claims).
- Templates: not built — criteria would be invented tolerances; the
  organization configures expectations per observation today.
