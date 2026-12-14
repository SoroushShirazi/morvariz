# Backup Script Contract Review (`deploy/windows/Backup-Database.ps1`)

Classification: VERIFIED (full 56-line source read before execution)

## Contract

- Params: `-Server` (default `localhost`), `-Database` (default EMPTY — throws `Pass -Database explicitly. Refusing to guess.`), `-OutFile` (default EMPTY → `<sharedDir>\<Database>-<utc-stamp>.bak`; requires `C:\DentalLabOsBackups` to exist).
- Connection: `sqlcmd -S $Server -E` (Windows auth; no passwords/usernames anywhere; nothing secret to leak).
- Operation: `BACKUP DATABASE [db] TO DISK with CHECKSUM, COMPRESSION, INIT, NAME=...` → `RESTORE VERIFYONLY` → prints path/bytes/SHA-256 → `BACKUP-OK`.
- Error handling: `$ErrorActionPreference='Stop'`; `Invoke-Sql` throws on nonzero `sqlcmd` exit (message includes output); unhandled throw under `-File` → nonzero process exit. No try/catch swallowing.
- Logging: step markers `[1/3][2/3][3/3]` + artifact identity lines; no secrets (paths/sizes/hashes only).

## Safety answers (from source)

1. Explicit scratch targeting: YES (`-Database`, `-Server`, `-OutFile` all explicit). 2. Explicit destination: YES (`-OutFile`). 3. Defaults to Dev: NO (empty default throws). 4. Defaults to Test: NO (same). 5. Overwrite existing backup: `INIT` overwrites the *named file* if it exists — mitigated by UTC-stamp default names; explicit `-OutFile` to an existing path WILL overwrite that file (operator must use fresh paths; drill used stamp default). 6. Unavailable source: sqlcmd fails → throw → nonzero exit. 7. SQL errors propagate: YES (exit code checked per call). 8. Reliable nonzero exit on failure: YES (throw → exit 1). 9. Independently verifiable: YES (path+bytes+SHA-256 printed; `VERIFYONLY` in-script; HEADERONLY/FILELISTONLY run separately in §8). 10. Repeatable procedure: YES with explicit params (recorded in runbook §14).

No script modification was necessary. No unsafe defaults found.
