# Dependency Map (load-bearing only)

```
[PID 3600 kill (user admin)] ──▶ Debug dotnet run / dotnet ef ──▶ isolated e2e velocity
                                                              │
[Test_E2E + migrated schema] ──▶ ALL e2e verification ──▶ every UI/backend claim
                                                              │
[Green master + verify/build gates] ──▶ every implementation task
                                                              │
[P1.AUTH.03 permission-matrix] ──▶ automation delay/approval nodes ──▶ grounded AI tools ──▶ pilot agent
[Learning Center shell] ──▶ role paths ──▶ tours ──▶ practice tenant
[Catalog additions] ──▶ templates ──▶ blueprint gallery (automatic)
[Copilot memory] ──▶ tool actions ──▶ agent pilot
```

Hard constraints:
- No product-code edits while a full-suite run is in flight (invalidates evidence).
- DB drops only with user-visible backup + recreate path (Test DBs), never Dev data, never Sazmanyar/SharePoint.
- `dotnet run` Debug is blocked until P0.INFRA.01; Release path (`dotnet run -c Release --no-build`, installed app) is the verified workaround.
- Memberless first-org flow is PROVEN working (installed app, 201) — any future 401 there is environmental (wrong host build), not a code regression, until proven otherwise.
