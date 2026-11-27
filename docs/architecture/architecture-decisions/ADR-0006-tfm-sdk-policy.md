# ADR-0006 — Target Framework net10.0 & SDK Policy

- **Status:** Accepted · **Date:** 2026-10-19 · **Grounding:** owner decision C-1 (M00).
- **Context/Problem:** TFM/EF pairing must be locked before M03 scaffolding; SQL Server 2019 compat must hold;
  SDK drift across machines must not break builds.

## Options
1. `net10.0` + SDK 10.0.402 pinned via `global.json` (accepted direction). 2. `net8.0` (older LTS, wider old-host support).
3. Floating SDK (no pin).

## Pros/Cons
- Opt1: + current LTS + newest EF/runtime, + matches installed SDK; − needs 10.x runtime on hosts (verify in ADR-0016).
- Opt2: + maximal host compat; − shorter remaining life, older EF baseline.
- Opt3: − unreproducible builds; rejected.

## Decision
`net10.0`, `global.json` pins SDK `10.0.402` (rollForward: latestFeature), LangVersion latest-major assumed by SDK.
Libraries stay on matching major (EF Core 10 — ADR-0007 validates SQL 2019 support). No opportunistic major bumps
without an ADR note; security patches monthly.

## Rationale
Owner-approved; net10 is the current LTS; EF Core 10 supports SQL Server 2012+ (2019 OK — validated by docs +
M03 spike, not assumed).

## Consequences
+ Long support window. − Hosts must run .NET 10 runtime (deployment checklist ADR-0016).

## Impact on contexts & M01
None (all contexts build on the same TFM). INV-VI (SQL 2019 only) unaffected.

## Risks & mitigations
Host lacks .NET 10 → M03 environment check fails fast with a clear error. Package incompat → M03 restore/build spike.

## Validation
M03: `dotnet --info` + build on clean checkout; EF→SQL 2019 connectivity spike (create/query/rowversion round-trip).

## Needs owner approval
None for TFM (C-1 approved). Any future TFM major change needs a new ADR + approval.
