# M02-Review — Independent Architecture Review (2026-10-19, pre-M03 gate)

Scope: verify M02 set from DISK (not from the M02 report), extract only M03-gating decisions, separate
irreversible choices, check M01/compat integrity. Constraints honored: no solution/code/DB/migration created,
no ADR status changed, no commit.

## 1. Method & evidence (all executed)

- `git status --short` → only untracked `README.md`, `.gitignore`, `docs/`; `git log` → still zero commits.
- Full disk reads: `architecture-decisions/index.md`, ADR-0001…0020 (all 20), `architecture-overview.md`,
  `dependency-rules.md`, `persistence-strategy.md`, `security-architecture.md`, `file-storage-architecture.md`,
  `background-processing.md`, `testing-strategy.md`, `deployment-and-operations.md`.
- Domain re-verification: D-01…D-07 fix lines grepped on disk (all present; `override-block` absent;
  both ADR-path refs canonical); INV/SM catalogs unchanged since M02.
- Status grep across ADRs → exactly 6 Accepted / 14 Proposed (matches index; no hidden promotion).
- Web evidence (2026-10-19): Microsoft Learn — EF Core 10 is LTS (to Nov 2028), requires .NET 10 runtime;
  SqlServer provider supports **SQL Server 2012 onwards**; `UseSqlServer` compat default is **150 (2019)** in
  EF10 (160 default starts only in EF11); new `json` type defaults apply only with `UseAzureSql`/compat 170+;
  `Microsoft.EntityFrameworkCore.SqlServer 10.0.12` targets `net10.0`; FluentValidation 12.x ships net8/net9
  assets (net10 via NuGet computed-compat); `Microsoft.Extensions.Validation 10.0.12` exists as built-in alternative.

## 2. New findings in this review (fixed minimally, reported separately — NO status touched)

- **F-01 Dangling cross-reference (fixed).** ADR-0005 said mail flows were noted "stub-safe" in ADR-0013/0015 —
  neither file mentions mail. Reworded to: mail adapter decision deferred to M04, no provider wired.
- **F-02 Typo (fixed).** ADR-0018 `cases/ordersomalies` → `cases/orders`.
- **F-03 Hidden-decision risk (fixed).** `architecture-overview.md` stated Proposed choices (schemas, Serilog/OTel,
  `/api/v1`) in flat tone. Added status-discipline pointer to `index.md`. Overview still introduces no rules.
- **F-04 Ambiguity (fixed).** `dependency-rules.md` row `Api → Application, Contracts?` → explicit conditional
  per ADR-0002. No rule changed.

## 3. M03-gating decision table (only what scaffolding needs)

| # | Topic (owner-required §) | ADR / status | Options | Recommendation + why | SQL2019 + net10 fit | Depends on | M03-essential? | Owner approval? |
|---|---|---|---|---|---|---|---|---|
| 1 | EF Core + base packages | 0007 Proposed | EF10 / EF8 / Dapper-only / DB-first | **EF Core 10** (`SqlServer`+`Design`+`Relational`, Identity EF, same major, latest stable at restore). TFM-aligned LTS; provider supports 2012+; compat default 150 in EF10; explicit `UseCompatibilityLevel(150)`, never `UseAzureSql` | 2019 OK (evidence §1); net10 required+present | 0006 Accepted | YES | YES |
| 2 | Solution/projects/deps | 0002 Accepted, 0003 Accepted-direction | 4+3 projects / layered / slicy | **4 src + 3 test projects**, module namespaces, no Contracts/Worker; `dependency-rules.md` enforced by NetArchTest | N/A (build) | 0008 (schemas shape DAL) | YES | Direction approved; acknowledge namespace convention |
| 3 | Tests on local SQL | 0015 Proposed | dedicated `DentalLabOs_Test` / LocalDB-first / InMemory | **Dedicated DB primary, LocalDB fallback scripted**; xUnit+WAF; NetArchTest + reset helper (restore-proof in M03, fallback: hand-rolled) | same engine as prod | 0007 | YES (harness) | YES (DB choice + new packages) |
| 4 | Config/secrets/logs | 0014 + 0013 Proposed | vault-now vs env-now; Serilog+OTel vs built-in | **Options+ValidateOnStart; user-secrets+env now, vault deferred**; Serilog+OTel+health in scaffold (console/file sinks dev) | N/A | 0016 (sinks final w/ target) | YES (mechanism) | YES (packages + vault-deferral) |
| 5 | File-store contract | 0009 Proposed | abstraction+local / varbinary / raw paths | **`IFileStore` port + local-FS dev root + fake** in M03; metadata schema comes with M07 entities | N/A | 0018 (purge later) | PARTIAL (port only) | YES port; backend NOT now |
| 6 | Outbox + jobs | 0010 + 0011 Proposed | outbox+relay+built-in / direct calls / Hangfire / broker | **Outbox table + relay worker + `IJobQueue` built-in** skeleton in M03; no Hangfire, no broker | same-DB txn | 0001 Accepted | YES (mechanics) | YES |
| 7 | Migrations + 2019 | 0007 Proposed | code-first / DB-first | **Code-first, per-module DbContext, compat-150-explicit, reviewed migrations**; M03 proves round-trip on a spike/infra table; first domain migration in M04 | compat 150 pinned | 0008 | YES (spike+conventions) | YES (with #1) |
| 8 | Security/authN for scaffold | 0005 Accepted + 0017 Proposed + 0004 Accepted | ports-then-Identity / Identity-now / role-names | **Ports (`ICurrentPrincipal`/`IMembershipResolver`) + anonymous health in M03**; Identity entities + handlers in M04 | N/A | 0004 Accepted | PARTIAL (ports) | Ports now; mechanics with M04 |

Package set for M03 (versions resolved at restore, recorded with evidence — never pre-pinned here):
`Microsoft.EntityFrameworkCore(.SqlServer/.Design)` 10.0.x · `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.x ·
validation: **FluentValidation 12.x (default)** vs DataAnnotations vs `Microsoft.Extensions.Validation` 10 (owner picks) ·
`Serilog.AspNetCore` + sinks · `OpenTelemetry.*` · `NetArchTest` (or fallback) · xUnit + WAF (framework borrows).
All are net10-restorable per §1 evidence except final proof = M03 restore log.

## 4. Irreversible / heavyweight choices — explicitly NOT required for M03

Prod store backend · scanner product · prod host & account · RPO/RTO · backup schedule detail · retention periods ·
AI provider/budget/terms · KPI/report budgets · temporal tables · Hangfire/Quartz · external broker · OIDC ·
mail/SMS provider · vault product · SoD final pairs (M04) · `Contracts`/`Worker` projects · OQ-S specialist inputs.
Each rides an abstraction (IFileStore, IJobQueue, ports, budgets-as-config) so scaffolding never locks it.
Nothing above was marked Accepted to unblock M03.

## 5. Compatibility verdicts

- **INV vs arch:** clean. Snapshots→EF config (0007); QC-block/scan-gate→server handlers + fail-closed defaults
  (0017/0009); decimal/UTC/rowversion/tenantId→conventions (persistence-strategy); idempotency→outbox/inbox+keys
  (0010); honest states→job/notification states (0011); issued-immutable→no-update APIs + tests (0018);
  last-owner→M04 tests (0005); scoped exports→licensed + audited (0019); platform blindness→default (0004/0017);
  automation gates→job payload perms (0011); AI proposals→M20 Eval gate (0020).
- **Ownership/boundaries:** schema-per-context + no-cross-FK + ID-only refs + tiny Common (0008, dependency-rules,
  0003). No god-aggregate, no shared entity bag.
- **Tenant isolation is 4-layered, not filter-only, not UI:** (a) membership-resolved tenant at boundary,
  (b) EF global filters + tested allowlist, (c) tenant in jobs/cache/file-keys/envelope/exports,
  (d) IDOR matrix incl. file/report/export/job (0004/0017/0015). Body-supplied tenantId untrusted; miss → 404-blind.
- **Layers:** dependency-rules table matches ADR-0002; Domain BCL-only; Api/Application/Infrastructure directions
  correct; arch-test enforcement scheduled M03 (not claimed green).
- **No hidden Accepted:** 6/14 split re-verified; F-03 qualifier added; zero code exists to hide placeholders in.

## 6. Short approval list for M03 (with defaults — approve/adjust per line)

- **A1.** EF Core 10 stack + explicit compat 150 + sequential-Guid PKs + `decimal(19,4)` → DEFAULT: approve.
- **A2.** Schema-per-context (22 names) + no-cross-FK rule → DEFAULT: approve.
- **A3.** Test DB: dedicated `DentalLabOs_Test` primary + LocalDB fallback → DEFAULT: approve.
- **A4.** New packages: FluentValidation (default) + Serilog + OTel + NetArchTest + reset-helper; exact versions at M03 restore → DEFAULT: approve set.
- **A5.** Vault deferred (env + user-secrets now) → DEFAULT: approve deferral.
- **A6.** `IFileStore` port + local dev root now; prod backend later → DEFAULT: approve.
- **A7.** Outbox + relay + built-in `IJobQueue`; no Hangfire → DEFAULT: approve.
- **A8.** URL `/api/v1` + RFC-9457 problem+json + keyset-default pagination + caps → DEFAULT: approve.
- M03 must record: resolved versions, restore log, EF→2019 spike results, arch-test green, DB scripts. First domain migration stays M04.

**Verdict:** M02 set is coherent and M03-ready PENDING the 8 approvals above. No statuses changed in this review.
STOPPING here — M03 starts only on explicit owner approval. No commit made.
