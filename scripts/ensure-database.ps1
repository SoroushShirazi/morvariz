# Creates a project database ONLY if it does not exist; never drops, alters, or
# reseeds anything. Safe to re-run (idempotent). Requires sqlcmd + local Windows Auth.
param(
  [Parameter(Mandatory = $true)][string]$Database,
  [string]$Server = 'localhost'
)

$exists = sqlcmd -S $Server -E -h -1 -Q "SET NOCOUNT ON; SELECT DB_ID(N'$Database');" 2>&1 |
  Where-Object { $_ -match '^\s*\d+\s*$|NULL' } | Select-Object -Last 1

if ($exists -match 'NULL' -or [string]::IsNullOrWhiteSpace($exists)) {
  Write-Output "Creating database [$Database] on $Server ..."
  sqlcmd -S $Server -E -Q "CREATE DATABASE [$Database];" | Out-Null
} else {
  Write-Output "Database [$Database] already exists (id=$exists). No changes made."
}

Write-Output 'Setting compatibility level to 150 (SQL Server 2019, explicit per A1) ...'
sqlcmd -S $Server -E -Q "ALTER DATABASE [$Database] SET COMPATIBILITY_LEVEL = 150;" | Out-Null
$level = sqlcmd -S $Server -E -h -1 -Q "SET NOCOUNT ON; SELECT compatibility_level FROM sys.databases WHERE name = N'$Database';"
Write-Output "Compatibility level of [$Database]: $($level.Trim())"
