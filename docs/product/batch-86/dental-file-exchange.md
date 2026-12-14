# Batch86 — Dental File Exchange (implemented, evidence-based)

Per-format support (`ExchangeFormats`, unit-tested):

| Format | Stored | Parsable in Studio | Round-trip tested |
|---|---|---|---|
| STL | yes | yes | yes (real-geometry E2E) |
| OBJ / PLY / GLB | yes | yes | no (parse only) |
| PDF / PNG / JPG / ZIP / TXT | yes | no (reference only) | n/a |

`gltf` previews locally only and is NOT server-stored. Statuses are
never conflated: stored ≠ parsed ≠ round-trip tested.

Import validation checks five server-verifiable facts
(format-identified, integrity, case-linked, studio-parsable,
size-within-limit) and records them in the package manifest — a
failed check is a recorded `passed:false`, not an exception, and
never fabricates linkage. Export pins the exact handoff asset
version + hash + prescription revision into an immutable manifest;
bytes move only through the existing asset download (byte-identical,
never normalized). Deleted or drifted sources block export with a
persisted Failed job (retryable) instead of silent rewriting.
