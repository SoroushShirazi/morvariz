# Batch108: provision the dedicated Demo database (DentalLabOs_Demo).
# SAFE: create-if-missing only (ensure-database.ps1), then EF migrations.
# Never touches Dev, Test, Test_E2E, Production, or any other database.
#
# Usage (from repo root):
#   powershell -ExecutionPolicy Bypass -File scripts/demo/setup-demo-db.ps1
& "$PSScriptRoot/../ensure-database.ps1" -Database 'DentalLabOs_Demo'
$env:ConnectionStrings__Default = 'Server=localhost;Database=DentalLabOs_Demo;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
dotnet ef database update --project "$PSScriptRoot/../../src/DentalLab.Infrastructure/DentalLab.Infrastructure.csproj" `
  --startup-project "$PSScriptRoot/../../src/DentalLab.Api/DentalLab.Api.csproj" `
  --context OperationsDbContext
