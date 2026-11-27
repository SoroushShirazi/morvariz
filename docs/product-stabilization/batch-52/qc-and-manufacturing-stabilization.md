# QC and Manufacturing Stabilization

Classification: FIXED (suspension guard on inspection/rework paths) | VERIFIED (all rules intact)

`RecordInspectionAsync` (fail-needs-reason, append-only) and `CreateReworkAsync` (idempotent per inspection) now enforce suspension via the shared guard; concurrent-start conflict, cross-tenant blinds, fail-history preservation, and `QualitySummary` rates re-verified green in the 361-test full run. No clinical thresholds invented, no QC policy changed (`quality.inspect/override` semantics untouched), RowVersion/transaction/idempotency protections preserved. Manufacturing remains status-tracking (no G-code/telemetry claims); `MatchReceipt` serializable + naturally idempotent (covered, unchanged).
