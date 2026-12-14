# Morvariz — Windows Installer Deep Report

**Release:** 1.1.0  
**Installer:** `artifacts/releases/1.1.0/DentalLabOS-Setup-1.1.0.exe`  
**SHA-256:** `1bec1372f66d97b4513276a3694da70cf2c928c24d58bb08b466e608cb597fd1`  
**Size:** 59,199,822 bytes  
**Signature:** **NotSigned** (no certificate available)

## 1. Installer technology

| Item | Value |
|---|---|
| Old installer | Custom PowerShell per-user layout (`Start-DentalLab.ps1`); no Setup.exe, no uninstall registration, no upgrade logic |
| New installer | **Inno Setup 6.7.3** |
| Official source | `https://github.com/jrsoftware/issrc/releases/tag/is-6_7_3` |
| Installed compiler | `C:\Users\sydev01\AppData\Local\Programs\Inno Setup 6\ISCC.exe` |
| Toolchain upgrade | Not needed; installed version is the latest stable referenced by official metadata |
| Setup mode | Per-user (`PrivilegesRequired=lowest`), no Windows service, no admin |

## 2. Package layout

```text
{localappdata}\Programs\DentalLabOS\
  app\                 self-contained API (204.7 MB, 504 files)
  frontend\            built SPA (6.1 MB, 61 files)
  tools\               Stop-DentalLab.ps1, Initialize-DentalLab.ps1
  Start-DentalLab.ps1
  Start-DentalLab.cmd
  dentallab.ico
  install.json         generated on postinstall
  RELEASE-NOTES.md
  ROLLBACK-GUIDE.md
  unins000.exe / .dat
```

Data is outside the installation:

```text
{localappdata}\DentalLabOS\data\
  files\   (preserved digital assets; 5,527 files / 42 MB in this install)
  logs\    (Serilog)
```

## 3. Lifecycle

### Fresh install

1. Prerequisite/runtime checks (self-contained .NET; no Node on target).
2. Copy app/frontend/tools.
3. Install `appsettings.json` only if it does not exist.
4. Postinstall helper creates `appsettings.Production.json` with random JWT/OTP secrets and default SQL Server connection if no config exists.
5. Run `DentalLab.Api.exe --migrate`.
6. Start app, wait for `/health/ready`.
7. Create shortcuts and uninstall entry.

**Test status:** file deployment and uninstall were tested with a separate AppId (`DentalLabOS-Setup-TEST.exe`). The fresh-install **postinstall/migration** path was not run end-to-end because it would create/use another database and port; actual postinstall was proven by the real upgrade path.

### Upgrade

1. `PrepareToInstall` extracts `Stop-DentalLab.ps1` and stops only `{app}\app\DentalLab.Api.exe`.
2. Inno copies new `app`/`frontend`/scripts; `appsettings*.json` are excluded.
3. `appsettings.json` is installed only if missing and marked `uninsneveruninstall`.
4. Existing `appsettings.Development.json` is preserved.
5. `Initialize-DentalLab.ps1` runs `--migrate` with existing environment/config.
6. Starts app hidden and waits for health; writes `install.json`.
7. Inno registers uninstaller/shortcuts.

**Actual upgrade result:** exit code 0; postinstall helper exit code 0; health 200; version 1.1.0+ca609e7.

### Repair / Reinstall

Not explicitly exercised. The package is idempotent at the file/service level (no service, fixed paths, no duplicate shortcuts in the same group), but a formal repair test remains outstanding.

### Uninstall

- Stops only the installed app path.
- Removes installed binaries/frontend/tools/shortcuts and uninstaller.
- Preserves `%LOCALAPPDATA%\DentalLabOS\data`.
- Preserves `appsettings.json` via `uninsneveruninstall`.
- Test variant uninstall returned exit code 0; the data directory was untouched; leftover test directory was removed manually because the test used an isolated test AppId.

## 4. Security review

| Item | Result |
|---|---|
| Admin requirement | None (`lowest`) |
| Service account | N/A (no service) |
| Secrets in payload | Development config excluded; base config has empty keys; fresh install generates random secrets |
| Secrets in logs | Installer/helper do not print secrets |
| Path traversal | Fixed install/data paths; no user-supplied file path execution |
| Command injection | Helper arguments are fixed/derived from install path |
| File permissions | User-local install/data; no system-wide ACL change |
| Code signing | **Unsigned**; Windows SmartScreen may warn |
| Package hash | Recorded in manifest/checksum |
| Uninstall data safety | Data directory is outside app; config protected |

## 5. Test matrix

| Scenario | Result |
|---|---|
| Installer compile | PASS |
| Test install to isolated AppId/path | PASS (exit 0) |
| Test uninstall | PASS (exit 0; app files removed; config preserved by policy) |
| Actual upgrade over 1.0.0 | PASS |
| Postinstall migration | PASS (M102/M103) |
| Postinstall app start | PASS (health 200) |
| Normal shortcut launcher | PASS (hidden Start-DentalLab.ps1; health 200) |
| Data/config preservation | PASS (hashes/counts) |
| Asset preservation | PASS (983/983 active keys) |
| Fresh-install postinstall/migration | NOT VERIFIED end-to-end |
| Repair/reinstall | NOT VERIFIED |
| Interrupted install | NOT VERIFIED |
| Migration failure/rollback | NOT VERIFIED in a live failure drill |
| Port conflict / missing runtime / insufficient disk | NOT VERIFIED |
| Code signing | FAIL/UNSIGNED |

## 6. Known limitations

- Unsigned installer.
- No Windows service/multi-user server mode; per-user local web app only.
- Uninstall preserves `appsettings.json` and the data directory by design.
- Fresh-install configuration generation is implemented but not exercised end-to-end.
- Inno `[Run]` postinstall failure does not automatically fail the Setup exit code; the helper and health must be checked after installation. The release verification did check them.
