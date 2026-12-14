# Batch86 — External System Inventory (verified)

| External system / class | Route | Classification |
|---|---|---|
| Local file exchange (STL/OBJ/PLY/GLB + PDFs/images) | Implemented, tested | **File-based** |
| Loopback test adapter (UI/orchestration tests) | Implemented, labeled SIMULATED | **Mock only** |
| exocad / 3Shape / scanners / mills / printers (API) | No SDK, license, credentials, hardware, or docs | **Blocked by vendor/license/hardware** |
| ISO 18618:2025 exchange | No legally usable schema material | **Blocked (no schema access)** |
| DICOM imaging | No clinical workflow (Batch84, unchanged) | **Not implemented** |
| Webhooks / callbacks / outbound calls | None by design (no unauthenticated ingress) | **Not implemented** |
| Live device telemetry | No evidence channel; only recorded job outcomes | **Not implemented** |

No system above is claimed connected without evidence. The registry
records intent (Registered) separately from proof (LastSuccessAtUtc,
set only by executed jobs).
