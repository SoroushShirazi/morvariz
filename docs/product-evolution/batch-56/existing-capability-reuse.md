# Existing Capability Reuse Map (Top P2 Candidates — For Future Approval)

Proves depth-over-breadth readiness: when each gated item is approved, it extends existing owners rather than duplicating systems.

- AV verdict integration: owner `DigitalAssetService` + `LocalFileStore` (sniff point becomes scan point); needs provider + per-version verdict binding + quarantine behavior; reuses upload pipeline, tenant keys, version chain. No new storage system.
- Per-site inventory scoping: owner `InventoryService` + `StockLocation` (site field on location, not a new entity); needs domain decision on site semantics; reuses ledger, OpKey, blind-404 patterns.
- Notification tracker selection: EXTERNAL choice first; if built, single outbox-backed dispatcher reusing `IOutboxWriter` + per-org depths — explicitly NOT a second Job/Case/ProductionTask system (Batch 53 decision stands).
- AI UI surface: owner `LaboratoryCopilotService` (already validated) + future renderer with sanitization test; needs provider + DPA + approval; reuses grounded-answer contract. No second automation engine (advisor stays advisory-only per Batch 47).

No code created; reuse proven by inspection of current owners, ports, and tests (all suite-green in-batch re-runs).
