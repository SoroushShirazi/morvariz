# DentalLab OS 1.1.5 - Rollback Guide

This guide is for the local per-user installation at:

`%LOCALAPPDATA%\Programs\DentalLabOS`

## Preconditions

Before an upgrade, create and verify:

1. SQL Server full backup of the configured database (for the default install: `DentalLabOs_Dev`).
2. Copy of `%LOCALAPPDATA%\Programs\DentalLabOS`.
3. Copy of `%LOCALAPPDATA%\DentalLabOS\data`.

The release run records these under:

`C:\Users\sydev01\DentalLabOS-Backups\20261108-pre-release`

## Rollback if the new app does not start

1. Stop the current app:
   `powershell -ExecutionPolicy Bypass -File "%LOCALAPPDATA%\Programs\DentalLabOS\tools\Stop-DentalLab.ps1" -InstallDir "%LOCALAPPDATA%\Programs\DentalLabOS"`
2. Restore the previous application directory from `app-before`.
3. Restore `%LOCALAPPDATA%\DentalLabOS\data` from `data-before` if data files were changed.
4. If migration M102 was applied and the old application cannot read the schema, restore the database backup. Do not run a destructive downgrade.
5. Start the previous app via `Start-DentalLab.ps1`.
6. Verify `/health/ready`, login and the key counts.

## Rollback database restore

Use SQL Server `RESTORE DATABASE` from the verified `.bak` with `WITH REPLACE` only after stopping the app and confirming no other database is targeted. The release backup was verified with `RESTORE VERIFYONLY` and a scratch-database restore count check.

## Data preservation rule

The installer never deletes:

- `%LOCALAPPDATA%\DentalLabOS\data`
- existing `appsettings*.json`
- the SQL Server database

Uninstalling the application must not be used as a data-deletion mechanism.
