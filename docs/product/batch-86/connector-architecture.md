# Batch86 — Connector Architecture (implemented)

Vendor-neutral boundary in `Application/Integration`:

- `IIntegrationConnector` (Kind, Version, Capabilities, Simulated,
  CheckAsync) + static `IntegrationConnectors` factory/registry.
- Only two implementations exist: `FileBasedConnector` (real local
  validation/manifests, zero external calls) and
  `TestAdapterConnector` (loopback, results prefixed SIMULATED, never
  an external id).
- Services resolve connectors by the registry row's recorded kind;
  `ConnectorVersion` is stamped at registration (never user-editable)
  and every job persists the version that executed it.
- Unknown kinds are rejected; capabilities gate every operation
  (`Supports` check before execution). Adding a future connector =
  new `IIntegrationConnector` + factory case + tests — no existing
  row or job is rewritten.

No `HttpClient`, no socket code, no background worker in this layer:
synchronous safe execution + durable `IntegrationJob` history. The
existing `IJobQueue` seam stays available for a future async
connector (documented, not wired — no second broker was created).
