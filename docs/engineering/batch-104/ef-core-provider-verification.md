# EF Core Provider Verification (Batch104)

Verified by source + build: no `Microsoft.EntityFrameworkCore.InMemory` / `Sqlite` packages anywhere (grep-clean); all persistence tests resolve SqlServer provider via `UseSqlServer(..., UseCompatibilityLevel(150))`. Consequence: every integration assertion (constraints, RowVersion, filters, translation, precision, transactions) proves SQL Server behavior — nothing relies on fake-provider semantics. `has-pending-model-changes`: clean (model↔snapshot consistent).
