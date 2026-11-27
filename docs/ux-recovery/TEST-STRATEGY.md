# Test strategy

1. `npm run verify` (encoding + i18n + `tsc --noEmit`) — must be green.
2. `npm run build` (vite) — must succeed.
3. Backend: Domain/Application/Infrastructure compile 0 errors;
   `dotnet test` UnitTests (564) + ArchitectureTests (10) + IntegrationTests
   (804) — full green required before Complete claims.
4. Migration M124 applied to `DentalLabOs_Dev`; tables verified in
   INFORMATION_SCHEMA.
5. Browser: login → admin journey (org profile, users, roles, departments,
   customers, workflow publish, first order, onboarding progress); multi-role
   context switch; technician task completion; QC reject→rework; version-pin
   check; tenant-isolation direct-API probes; failure-recovery (validation,
   expired session, stale record).
6. Screenshot matrix: 1440/1280/768/390 × fa/en over the 17 priority routes.
7. Never weaken tests to go green; pre-existing E2E drift stays red until
   re-baselined separately.
