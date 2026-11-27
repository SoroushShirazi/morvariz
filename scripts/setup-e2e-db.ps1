# Batch73 T1: dedicated E2E database bootstrap (DentalLabOs_Test_E2E).
# Uses ONLY the approved safe mechanism: ensure-database.ps1 creates the DB if
# missing (never drops/alters/reseeds anything), then EF applies migrations —
# the exact pattern of scripts/setup-testdb.ps1. Never touches Dev, Test, or
# any other database. A dedicated DB means browser E2E fixtures can never
# contaminate the shared Test DB that integration runs and other worktrees use.
#
# Usage (from repo root):
#   powershell -ExecutionPolicy Bypass -File scripts/setup-e2e-db.ps1
& "$PSScriptRoot/ensure-database.ps1" -Database 'DentalLabOs_Test_E2E'
# Pass --connection explicitly. Setting ConnectionStrings__Default alone was not
# enough: `dotnet ef` resolved the startup project's configuration and migrated a
# DIFFERENT database while this script printed "Done.", leaving the E2E database
# empty (no __EFMigrationsHistory) and the API answering /health/ready with 503.
# An explicit --connection removes the ambiguity entirely.
$e2eConnection = 'Server=localhost;Database=DentalLabOs_Test_E2E;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
$env:ConnectionStrings__Default = $e2eConnection
dotnet ef database update --project "$PSScriptRoot/../src/DentalLab.Infrastructure/DentalLab.Infrastructure.csproj" `
  --startup-project "$PSScriptRoot/../src/DentalLab.Api/DentalLab.Api.csproj" `
  --context OperationsDbContext `
  --connection $e2eConnection
