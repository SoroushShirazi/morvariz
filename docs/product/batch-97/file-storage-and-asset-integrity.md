# File Storage & Asset Integrity (Batch97 — source + live portal evidence)

- Lifecycle: upload (allowlist + content sniffing, per-org namespace, StorageKey unique) → metadata (hash, size, content type) → versioning (supersedes chain, no overwrite) → download (ownership-checked) → export (declared scope) → evidence links (NCR/inspection attachments). No malware scanning exists or is claimed.
- Isolation: org-namespaced keys; cross-org download → blind 404 (tested backend + live E2E-10 pattern). Path traversal guarded by key construction (no raw paths accepted).
- Integrity: hash recorded at upload; extension/content mismatch rejected; partial uploads fail closed (no orphan bytes served — rows reference stored bytes only); duplicates handled by version chain, not silent overwrite.
- Executed: portal file-size spec (real, beyond kilobytes) + billing PDF proof-of-delivery + batch97 events check. Backup relationship: DB backup without filestore is incomplete (Batch95, unchanged — no new backup executed).
- No retained tree modified or deleted; no user files touched.
