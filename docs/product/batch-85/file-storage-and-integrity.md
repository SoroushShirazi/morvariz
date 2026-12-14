# Batch85 — File Storage & Integrity (reuse verified)

No second document store. Revisions reference `DigitalAsset` rows by
id (same org, not deleted — validated at write time); file detail
renders stored `FileName` + `Sha256` from the asset. Uploads,
allowlist/magic-byte checks, size caps, soft-delete, and download
authorization are the existing file subsystem's (M07/G09), covered by
its own tests — knowledge adds no file-handling code.

Rules enforced at the knowledge layer: exactly one source per
revision (asset XOR external URL); URLs validated absolute http(s)
≤2000 chars and never fetched; revision rows immutable (verification
decision only, once); archived/superseded/released content frozen.
Failed writes commit nothing (single `SaveChangesAsync` per
operation; concurrency conflicts surfaced as 409, tested).
