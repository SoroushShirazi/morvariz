# Batch86 — External Dependency Register

| Dependency | Needed for | Status | Evidence |
|---|---|---|---|
| exocad API/SDK + credentials | CAD connector | Blocked | No public integration docs or test access available |
| 3Shape API/SDK + credentials | CAD connector | Blocked | Same as above |
| Scanner platform APIs | Scan import | Blocked | Same as above |
| Mill/printer SDKs + hardware | CAM/device connectors | Blocked | No SDK, sandbox, or hardware |
| ISO 18618:2025 schema (legally usable) | XML conformance | Blocked | No schema access (Batch84 carry) |
| DICOM use case + viewers | Imaging | Not applicable | No clinical workflow (Batch84 carry) |
| Secret manager | Credential values | None in-repo | Deployment env vars (documented mechanism) |
| Vendor sandbox accounts | Any live/tested integration | Blocked | None provisioned |

Nothing in this batch waits silently on these: every blocked item
has a classified, labeled, tested fallback position (file-based /
simulated / not-built).
