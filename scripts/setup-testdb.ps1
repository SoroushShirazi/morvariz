# Test database bootstrap: ensure DentalLabOs_Test exists, then apply EF migrations.
# The xUnit harness also migrates on startup; this script is for explicit/local runs.
# Never touches any other database.
& "$PSScriptRoot/ensure-database.ps1" -Database 'DentalLabOs_Test'
$env:ConnectionStrings__Default = 'Server=localhost;Database=DentalLabOs_Test;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
dotnet ef database update --project "$PSScriptRoot/../src/DentalLab.Infrastructure/DentalLab.Infrastructure.csproj" `
  --startup-project "$PSScriptRoot/../src/DentalLab.Api/DentalLab.Api.csproj" `
  --context OperationsDbContext
