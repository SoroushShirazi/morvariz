# Remaining Risk Register (Batch96)

- Legacy grandfathering permits API access pre-provisioning; labeled and tested, but a strict default-deny would need a migration backfill (decision open).
- `platform.admin` string exists; string-only risk (no capability) — keep зареzerwowane, never wire to cross-org reads.
- Usage meters are snapshots, not quotas; any future enforcement needs race-safe limit checks (unbuilt).
- Export Ready records caller-supplied summary/hash verbatim; content verification lives in the authorized job (unbuilt for large blobs).
- File-sink log redaction still caller-dependent (Batch95 risk, unchanged).
- No staging/prod, vault, scanner, scheduler (external, unchanged).
