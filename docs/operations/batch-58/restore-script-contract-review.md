# Restore Script Contract Review (`deploy/windows/Restore-Verify.ps1`)

Classification: VERIFIED (full 93-line source read before execution)

## Contract

- Params: `-Server` (default `localhost`), `-SourceDatabase`/`-BackupFile`/`-RestoreName` (all mandatory — throw when empty), `-Keep` switch (default: drop the restored copy after verification).
- Connection: `sqlcmd -S $Server -E` per call (`-d` per database); Windows auth only.
- Flow: [1/6] refuse if restore target exists → [2/6] source facts read-only (migration count + latest) → [3/6] `RESTORE FILELISTONLY` (positional parse LogicalName/Type) + `RESTORE ... WITH RECOVERY, MOVE` to instance data/log paths → [4/6] `DBCC CHECKDB ... WITH NO_INFOMSGS` → [5/6] compare migration count + latest + `ONLINE` state (MISMATCH throws) → [6/6] drop unless `-Keep` → `RESTORE-VERIFY-OK`.
- Error handling: `$ErrorActionPreference='Stop'`; every sqlcmd call exit-checked; mismatches throw; unhandled throw → nonzero exit.

## Safety answers (from source)

- Different-DB restore: YES (`MOVE` to `${RestoreName}.mdf/_log.ldf`; never touches source files). Accidental Dev/Test targeting: only if operator passes those names explicitly — all three names are mandatory explicit params (no defaults to fall back on); drill used `-Keep` + scratch names + pre-creation absence checks.
- Existing-DB overwrite: REFUSED (`[1/6]` guard throws). Missing backup: throws before any SQL. Invalid/corrupt backup: `FILELISTONLY`/restore/sqlcmd fails → throw → nonzero exit (negative-path tests §13 confirm on scratch copies).
- `ONLINE` verified: YES (`state_desc` must equal `ONLINE`). `VERIFYONLY`-only: NO — full restore + `CHECKDB` + content comparison are integral (this is why the script qualifies as restore-verification, not backup-verification).
- Content beyond migrations: migration count/latest only — deeper row/relationship checks performed independently in §10 (script intentionally minimal; independent verification is the point).

No script modification was necessary. No unsafe defaults found.
