# Integration & File Requirements — Morvariz

## File formats & sizes (lab reality, [K] — confirm per customer hardware in M07)
- In: STL (binary/ASCII), OBJ, PLY (scans/designs), PDF (prescriptions), PNG/JPEG (shade/photos),
  ZIP (bundles). CAD/CAM export flavors vary by scanner — accept by allowlist + sniff, never by
  extension alone **[R: INV-018]**.
- Size posture: per-file cap configurable (M03 default 200MB); resumable/chunked upload only where
  measured need exists (REQ-FLE-05); progress + cancellation for long ops; virus/malformed scan gate
  before ANY grant **[R: INV-008]**.
- Metadata per version: key(random), size, SHA-256, sniffed type, uploader, timestamp, scan state,
  case/line/design linkage, retention class **[R]**.

## Storage & lifecycle
- Bytes in pluggable store, metadata in SQL; dev = local rooted volume; prod backend undecided
  (select on measured need, not fashion) **[R: ADR-0009]**.
- Versions append-only; approved version flagged, never silently replaced; purge = authorized +
  audited + ref-checked + hold-gated with dry-run first **[R: INV-017/019]**.
- Internal paths never leak (opaque keys, short grants re-checking permission) **[R]**.

## External systems (adapters, all behind ports; `complete` only with real API + credential + live test)
- Carriers: tracking + POD webhooks (signed, idempotent, replay-guarded) **[R]**.
- Payment providers: confirm/allocation webhooks with provider-event-id dedupe **[R]**.
- Mail/SMS/push: templated adapters with honest delivery states **[R]**.
- Accounting export: invoice/credit/payment summaries (CSV/API) — GL stays external **[R]**.
- CAD/CAM & scanners: file-level interop first; API/telemetry only with real permitted integration **[R]**.
- Scanner/AV for the file gate: product decision at M07 (fail-closed backlog until then) **[R]**.

## Reliability contract (every integration)
At-least-once delivery + consumer idempotency + bounded retry + dead-letter + alert + replay
protection where applicable; provider outage yields honest `failed`, never fabricated success **[R]**.
