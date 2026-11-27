# Morvariz - Windows Server installer wizard

The repository now builds a real Windows setup wizard for the multi-user server
mode. It installs the application and, when needed, SQL Server Express in one
flow.

## What the wizard installs

- Self-contained win-x64 API (`DentalLab.Api.exe`) - no .NET runtime/SDK required
  on the target.
- Production frontend bundle served by the API (no Node.js required on the
  target).
- SQL Server Express 2019 (`SQLEXPRESS`) when the instance is missing and the
  option is checked. This is an online download from Microsoft and needs
  internet access.
- A `DentalLabOs` Windows service (auto-start, LocalSystem).
- The application database (`DentalLabOs`) and all EF migrations.
- A Windows Firewall inbound rule for the configured HTTP port.
- Start Menu and optional desktop shortcuts to `http://localhost:<port>`.

No default login exists. After install, open the app and register the owner
account through the normal first-run flow.

## Build the installer

Build machine prerequisites:

- .NET SDK pinned by `global.json` (10.0.402)
- Node.js 20+ and npm (frontend build)
- Inno Setup 6 (`ISCC.exe`)

Install Inno Setup for the current user if missing:

```powershell
winget install JRSoftware.InnoSetup --scope user --silent
```

Build:

```powershell
powershell -ExecutionPolicy Bypass -File deploy/windows/Build-Installer.ps1 -Version 0.4.0
```

Output:

```text
deploy/windows/out/DentalLabOS-Setup-0.4.0.exe
```

`stage/`, `prereq/`, and `out/` are build artifacts and are git-ignored. Copy the
setup exe to the target server.

## Target server prerequisites

- Windows Server 2016+ (64-bit)
- Administrator rights
- Internet access if SQL Server Express is not already installed (the SQL
  bootstrapper downloads Express media)
- A free TCP port for the app (default `5199`)
- SQL Server 2019+ compatibility is required

The target does not need .NET SDK, Node.js, or npm.

## Wizard fields

| Field | Default | Notes |
|---|---|---|
| SQL Server connection string | `Server=localhost\SQLEXPRESS;Database=DentalLabOs;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True` | Use an existing SQL Server if desired |
| HTTP port | `5199` | Opened in Windows Firewall |
| Data directory | `C:\ProgramData\DentalLabOS` | Uploaded files live outside the install directory |
| Install SQL Server Express 2019 | checked | Uncheck to use an existing SQL Server. If you use an existing SQL Server, make sure the `NT AUTHORITY\SYSTEM` service account can create/migrate the database, or use a SQL login in the connection string. |

The wizard generates a random JWT signing key and a random OTP national-code
pepper, writes `appsettings.Production.json`, applies migrations, registers the
service, waits for `/health/ready`, and opens the browser.

## Installed layout

```text
C:\Program Files\DentalLabOS\app\        application binaries + frontend
C:\Program Files\DentalLabOS\deploy\     install/uninstall/verify helper scripts
C:\Program Files\DentalLabOS\app\appsettings.Production.json
C:\ProgramData\DentalLabOS\files\        uploaded asset bytes
Database: DentalLabOs on <SQL instance>
Service: DentalLabOs (LocalSystem, automatic)
```

The production config is ACL-locked to SYSTEM and Administrators.

## First run

1. Open `http://localhost:<port>` on the server, or
   `http://<server-ip>:<port>` from a lab workstation.
2. Register the owner account and confirm it through the configured mail
   delivery (development inbox only in Development; production uses the
   configured sender).
3. Create the first organization and re-login with the organization context.

## Upgrade

Run the new `Morvariz-Setup-<version>.exe` as Administrator over the existing
installation. The wizard stops and removes the previous service/app, preserves
the database and `C:\ProgramData\DentalLabOS`, copies the new build, applies
migrations, and starts the service again.

## Uninstall

Use Windows **Apps & Features** / the Start Menu uninstaller, or:

```powershell
powershell -ExecutionPolicy Bypass -File deploy/windows/Uninstall.ps1
```

The uninstaller stops/removes the service and application files. The SQL
database and data directory are preserved by default. Removing the data
directory requires the explicit `-RemoveData` confirmation; the database is
never dropped by the uninstaller.

## LAN / HTTPS

The wizard binds Kestrel to `0.0.0.0:<port>` and opens the firewall, so lab
workstations can connect by server IP. HTTPS is **not** configured by this
wizard. For production internet exposure, put IIS/nginx (or another TLS reverse
proxy) in front of the service and use a certificate.

## Verification and backup

- Health: `http://127.0.0.1:<port>/health/ready`
- Install receipt: `C:\Program Files\DentalLabOS\app\install.json`
- Integrity: `powershell -ExecutionPolicy Bypass -File deploy/windows/Verify-Installation.ps1 -TargetDir <stage>`
- Database backup: `deploy/windows/Backup-Database.ps1`

## Known limitations

- The setup exe is **not code-signed** (no certificate in this repository).
- SQL Server Express is downloaded online during install; an offline media
  bundle is not included.
- SQL Server Express is suitable for a single server/laboratory, not a
  multi-node SQL cluster.
- HTTPS and certificate management are not automated.
- The wizard was compiled and its PowerShell installer scripts parsed; a full
  elevated install/uninstall round-trip requires an Administrator on a clean
  Windows Server VM and is not claimed here.
- OTP/SMS has no real provider wired in Production; OTP requests fail closed
  until `ISmsSender` is implemented and `Sms:Provider` is configured.
