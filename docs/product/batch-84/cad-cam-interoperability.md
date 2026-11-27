# Batch84 — CAD/CAM Interoperability (investigation + boundary)

Findings (source-verified): no ISO 18618, DICOM, exocad/3Shape, or CAD
export code anywhere in `src/`; roadmap stubs only (PLANNED/BLOCKED).
Real format support today: STL/OBJ/PLY parse + GLB parse (+ local GLTF
preview) via three.js loaders; server allowlist 9 types with magic-byte
sniffing; provenance preserved; no exports.

Decision: NO exchange adapter, NO ISO-conformity claim, NO vendor
connector (no licensed schema, SDK, credentials, or hardware available —
all classified External dependency / License required). The internal
model (`Case`, lines, assets+versions, handoffs, measurements) is
adapter-ready: exact-version references and tenant scoping already exist
for any future versioned mapping. Claiming more would be fabrication.
