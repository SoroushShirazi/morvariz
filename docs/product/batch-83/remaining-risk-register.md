# Batch83 — Remaining Risk Register

| # | Risk | Severity | Status |
|---|---|---|---|
| R1 | Overview is one more CaseDetail query fan-out (~15 reads); heavy cases (100s of tasks/inspections) rely on caps, not yet profiled at scale | P2 | Bounded by design; needs large-case timing before pilot |
| R2 | `rework-team` shows only Open rework; InProgress/Blocked team rework visible only via personal bucket or case | P3 | Documented scope; consistent with existing bucket splits |
| R3 | No physical-device pass for new sections/buckets | P3 | Primitives reused; not device-tested |
| R4 | Portal progress projection still absent (contract only) | P3 | Human decision, explicitly not built |
| R5 | No global record search for handoffs/inspections (federated palette only) | P3 | Deliberate (doc decision) |
| R6 | R-shell exit-animation stall (Batch81 R1) | P2 | Untouched, pre-existing |
| R7 | FA/AR/DE copy for new keys is translation, not reviewed | P3 | EN verified; others need linguistic pass |
