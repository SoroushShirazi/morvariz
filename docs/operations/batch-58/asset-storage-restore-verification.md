# Asset Storage Restore Verification

Classification: VERIFIED (file-level; app-level download proven in §10)

- Original (seed): `<TEMP>\bd58\20261103-01\src\00c2f352...\20261103\9ec10bc0....stl`, 184 bytes, SHA-256 `23E079E5FAE4BF25AF427CEE32D86E991DDF2A7C078084864119223A09BC2D40`.
- Backup: robocopy `/MIR` src → backup dir; exit 1 (success: files copied, no failures); count 1; SHA identical.
- Restore: robocopy backup → rst dir; exit 1; count 1; 184 bytes; SHA identical (`match=True`).
- Reference integrity: restored DB `StorageKey` matches on-disk tenant/date/guid layout; `DownloadAsync` via `LocalFileStore` against the restored dir returns byte-identical content (see §10).
- Scope honesty: single synthetic asset + metadata pair; no production volume, no scheduler, no cross-file consistency beyond the fixture. Storage backup mechanism is manual copy with hash verification (no product feature exists — documented, not built).
