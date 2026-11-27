# Database Test Provider Matrix (Batch102)

Unit: no DB. Architecture: static rules only. Integration: REAL SQL Server (`DentalLabOs_Test`, SqlClient, Respawn) — 559 green this batch. No EF InMemory, no SQLite anywhere (verified: no InMemory/Sqlite packages in test projects) — so no provider-confusion risk. Playwright real E2E: isolated Test_E2E. No test touches Dev/Production (connection strings point only at Test/Test_E2E in harness + approved scripts).
