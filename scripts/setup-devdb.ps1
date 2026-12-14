# Dev database bootstrap: ensure DentalLabOs_Dev exists, then apply EF migrations.
# Never touches any other database.
& "$PSScriptRoot/ensure-database.ps1" -Database 'DentalLabOs_Dev'
dotnet ef database update --project "$PSScriptRoot/../src/DentalLab.Infrastructure/DentalLab.Infrastructure.csproj" `
  --startup-project "$PSScriptRoot/../src/DentalLab.Api/DentalLab.Api.csproj" `
  --context OperationsDbContext
