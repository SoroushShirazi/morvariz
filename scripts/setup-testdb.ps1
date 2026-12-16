# Test database bootstrap: ensure DentalLabOs_Test exists, then apply EF migrations.
# The xUnit harness also migrates on startup; this script is for explicit/local runs.
# Never touches any other database.
& "$PSScriptRoot/ensure-database.ps1" -Database 'DentalLabOs_Test'
# Explicit --connection: the EF design-time factory does NOT read
# ConnectionStrings__Default from the environment (same trap as setup-e2e-db.ps1).
$testConnection = 'Server=localhost;Database=DentalLabOs_Test;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
$env:ConnectionStrings__Default = $testConnection
dotnet ef database update --project "$PSScriptRoot/../src/DentalLab.Infrastructure/DentalLab.Infrastructure.csproj" `
  --startup-project "$PSScriptRoot/../src/DentalLab.Api/DentalLab.Api.csproj" `
  --context OperationsDbContext --connection $testConnection
